using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Background worker processing transactional Outbox events.
/// Asynchronously performs AI classification, priority scoring, duplicate detection,
/// and suspicious activity analysis without blocking HTTP request intake.
/// </summary>
public class OutboxBackgroundWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxBackgroundWorker> _logger;

    public OutboxBackgroundWorker(IServiceScopeFactory scopeFactory, ILogger<OutboxBackgroundWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxBackgroundWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error processing outbox messages.");
            }

            // Sleep 2 seconds before next poll
            await Task.Delay(2000, stoppingToken);
        }

        _logger.LogInformation("OutboxBackgroundWorker stopped.");
    }

    public async Task ProcessBatchAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var aiProvider = scope.ServiceProvider.GetRequiredService<IAiProvider>();
        var scoringStrategy = scope.ServiceProvider.GetRequiredService<IPriorityScoringStrategy>();
        var duplicateDetector = scope.ServiceProvider.GetRequiredService<IDuplicateDetector>();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutbox>();

        var pendingMessages = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && (m.NextAttemptAtUtc == null || m.NextAttemptAtUtc <= DateTime.UtcNow))
            .OrderBy(m => m.OccurredAtUtc)
            .Take(20)
            .ToListAsync(ct);

        if (pendingMessages.Count == 0) return;

        foreach (var msg in pendingMessages)
        {
            try
            {
                if (msg.Type == EventTypes.RequestSubmitted)
                {
                    await HandleRequestSubmittedAsync(msg, db, aiProvider, scoringStrategy, duplicateDetector, outbox, ct);
                }

                msg.ProcessedAtUtc = DateTime.UtcNow;
                msg.LastError = null;
            }
            catch (Exception ex)
            {
                msg.AttemptCount++;
                msg.LastError = ex.Message;
                msg.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, msg.AttemptCount)));
                _logger.LogError(ex, "Failed to process outbox message {MessageId} of type {Type}", msg.Id, msg.Type);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task HandleRequestSubmittedAsync(
        OutboxMessage msg,
        AppDbContext db,
        IAiProvider aiProvider,
        IPriorityScoringStrategy scoringStrategy,
        IDuplicateDetector duplicateDetector,
        IOutbox outbox,
        CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<RequestSubmittedEvent>(
            msg.PayloadJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (evt == null) return;

        var request = await db.AssistanceRequests.FirstOrDefaultAsync(x => x.Id == evt.RequestId, ct);
        if (request == null) return;

        // 1. AI Triage: Classification & Priority Analysis
        var triageInput = new AiTriageInput(
            Category: request.Category.ToString(),
            DeclaredUrgency: request.DeclaredPriority.ToString(),
            PeopleAffected: request.PeopleAffected,
            District: request.District ?? "Western",
            DescriptionCleaned: request.Description);

        var triageResult = await aiProvider.AnalyzeRequestAsync(triageInput, ct);

        // 2. Deterministic Vulnerability Priority Scoring Strategy
        HouseholdProfile? household = null;
        if (request.HouseholdProfileId.HasValue)
        {
            household = await db.HouseholdProfiles.FirstOrDefaultAsync(h => h.Id == request.HouseholdProfileId.Value, ct);
        }

        var scoringContext = new PriorityScoringContext(
            DeclaredPriority: request.DeclaredPriority,
            PeopleAffected: request.PeopleAffected,
            HasElderly: household?.HasElderly ?? false,
            HasChildren: household?.HasChildren ?? false,
            HasDisabledMember: household?.HasDisabledMember ?? false,
            Category: request.Category,
            CreatedAtUtc: request.CreatedAtUtc);

        var scoreResult = scoringStrategy.CalculateScore(scoringContext);

        // 3. Save Priority AI Recommendation row (Pending human oversight)
        var priorityRec = new AiRecommendation
        {
            Type = AiRecommendationType.Priority,
            TargetEntityType = "AssistanceRequest",
            TargetEntityId = request.Id,
            RequestId = request.Id,
            ModelName = triageResult.IsFallback ? "HeuristicPriorityEngine" : "ReliefNet-Triage",
            ModelVersion = triageResult.IsFallback ? "v1.0-rules" : "v4.1",
            InputSummary = $"People: {request.PeopleAffected}, Category: {request.Category}, DeclaredPriority: {request.DeclaredPriority}",
            OutputJson = JsonSerializer.Serialize(new { scoreResult.Score, scoreResult.RecommendedPriority, scoreResult.PriorityBracket }),
            SuggestedValue = scoreResult.PriorityBracket,
            ConfidenceScore = triageResult.Confidence,
            Rationale = $"{scoreResult.Rationale} ({triageResult.Rationale})",
            IsFallbackRule = triageResult.IsFallback,
            Status = RecommendationStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };
        await db.AiRecommendations.AddAsync(priorityRec, ct);

        // 4. Duplicate Detection (flag only, never delete or auto-merge)
        var duplicateMatches = await duplicateDetector.DetectDuplicatesAsync(request, ct);
        foreach (var dup in duplicateMatches)
        {
            // Check if duplicate candidate already flagged
            bool exists = await db.DuplicateCandidates.AnyAsync(d =>
                (d.RequestId == request.Id && d.CandidateRequestId == dup.CandidateRequestId) ||
                (d.RequestId == dup.CandidateRequestId && d.CandidateRequestId == request.Id), ct);

            if (!exists)
            {
                var candidateEntity = new DuplicateCandidate
                {
                    RequestId = request.Id,
                    CandidateRequestId = dup.CandidateRequestId,
                    SimilarityScore = dup.SimilarityScore,
                    Status = DuplicateStatus.Pending,
                    ReviewedByUserId = null,
                    ReviewedAtUtc = null
                };
                await db.DuplicateCandidates.AddAsync(candidateEntity, ct);
            }
        }

        // 5. Suspicious Request Detection
        if (request.PeopleAffected > 25 || request.Description.Length < 10)
        {
            request.IsFlaggedSuspicious = true;
            request.SuspiciousReason = "High affected count or abnormally brief description flagged for manual case manager verification.";
            db.AssistanceRequests.Update(request);
        }

        // 6. Enqueue AiRecommendationCreated domain event
        await outbox.EnqueueAsync(
            EventTypes.AiRecommendationCreated,
            new AiRecommendationCreatedEvent(priorityRec.Id, request.Id, priorityRec.SuggestedValue, priorityRec.ConfidenceScore, priorityRec.IsFallbackRule),
            null, ct);
    }
}
