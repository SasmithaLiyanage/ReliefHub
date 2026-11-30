using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services.Requests;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Background worker processing transactional Outbox RequestSubmitted events.
/// Asynchronously performs Gemini AI urgency scoring, duplicate detection,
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

            try
            {
                await Task.Delay(2000, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("OutboxBackgroundWorker stopped.");
    }

    public async Task ProcessBatchAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var aiProvider = scope.ServiceProvider.GetRequiredService<IAiProvider>();
        var duplicateDetector = scope.ServiceProvider.GetRequiredService<IDuplicateDetector>();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutbox>();
        var realtime = scope.ServiceProvider.GetService<IRealtimeNotifier>();

        var pendingMessages = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null &&
                        m.Type == EventTypes.RequestSubmitted &&
                        (m.NextAttemptAtUtc == null || m.NextAttemptAtUtc <= DateTime.UtcNow))
            .OrderBy(m => m.OccurredAtUtc)
            .Take(20)
            .ToListAsync(ct);

        if (pendingMessages.Count == 0) return;

        var createdRecommendations = new List<(AiRecommendation Rec, decimal UrgencyScore)>();

        foreach (var msg in pendingMessages)
        {
            try
            {
                var created = await HandleRequestSubmittedAsync(msg, db, aiProvider, duplicateDetector, outbox, ct);
                if (created.HasValue)
                {
                    createdRecommendations.Add(created.Value);
                }

                msg.ProcessedAtUtc = DateTime.UtcNow;
                msg.LastError = null;
            }
            catch (Exception ex)
            {
                msg.AttemptCount++;
                msg.LastError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
                msg.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, msg.AttemptCount)));
                _logger.LogError(ex, "Failed to process outbox message {MessageId} of type {Type} (attempt {Attempt})", msg.Id, msg.Type, msg.AttemptCount);
            }
        }

        await db.SaveChangesAsync(ct);

        if (realtime != null)
        {
            foreach (var (rec, urgencyScore) in createdRecommendations)
            {
                try
                {
                    await realtime.NotifyAllAsync("AiRecommendationCreated", new
                    {
                        id = rec.Id,
                        requestId = rec.RequestId,
                        recommendedPriority = rec.SuggestedValue,
                        urgencyScore,
                        confidence = rec.ConfidenceScore * 100m,
                        isFallbackRule = rec.IsFallbackRule
                    }, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "SignalR broadcast failed for AiRecommendationCreated {RecommendationId}", rec.Id);
                }
            }
        }
    }

    private async Task<(AiRecommendation Rec, decimal UrgencyScore)?> HandleRequestSubmittedAsync(
        OutboxMessage msg,
        AppDbContext db,
        IAiProvider aiProvider,
        IDuplicateDetector duplicateDetector,
        IOutbox outbox,
        CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<RequestSubmittedEvent>(
            msg.PayloadJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (evt == null) return null;

        var request = await db.AssistanceRequests.FirstOrDefaultAsync(x => x.Id == evt.RequestId, ct);
        if (request == null) return null;

        // Avoid duplicate recommendation creation if outbox message is retried after partial work
        var existingRec = await db.AiRecommendations
            .FirstOrDefaultAsync(x => x.RequestId == request.Id && x.Type == AiRecommendationType.Priority, ct);
        if (existingRec != null)
        {
            return null;
        }

        // 1. Load household vulnerability flags and build scrubbed AI input
        HouseholdProfile? household = null;
        if (request.HouseholdProfileId.HasValue)
        {
            household = await db.HouseholdProfiles.AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == request.HouseholdProfileId.Value, ct);
        }

        var triageInput = AiTriageHelper.BuildInput(request, household);
        var triageResult = await aiProvider.AnalyzeRequestAsync(triageInput, ct);

        var outputJson = triageResult.RawOutputJson ?? JsonSerializer.Serialize(new
        {
            urgencyScore = triageResult.PriorityScore,
            priority = triageResult.RecommendedPriority,
            confidence = triageResult.Confidence,
            category = triageResult.RecommendedCategory,
            rationale = triageResult.Rationale,
            isLikelySpam = triageResult.IsLikelySpam,
            missingInformation = triageResult.MissingInformation ?? Array.Empty<string>(),
            isFallback = triageResult.IsFallback,
            fallbackReason = triageResult.FallbackReason
        });

        // 2. Save Priority AI Recommendation row (Pending human oversight; never auto-applied to AssistanceRequest)
        var priorityRec = new AiRecommendation
        {
            Type = AiRecommendationType.Priority,
            TargetEntityType = "AssistanceRequest",
            TargetEntityId = request.Id,
            RequestId = request.Id,
            ModelName = triageResult.ModelName ?? (triageResult.IsFallback ? "HeuristicPriorityEngine" : "Gemini"),
            ModelVersion = triageResult.ModelVersion ?? (triageResult.IsFallback ? "v1.0-rules" : "gemini-v1beta"),
            InputSummary = $"People: {triageInput.HouseholdSize ?? triageInput.PeopleAffected}, Category: {request.Category}, DeclaredPriority: {request.DeclaredPriority}, District: {request.District ?? "Unknown"}",
            OutputJson = outputJson,
            SuggestedValue = triageResult.RecommendedPriority,
            ConfidenceScore = triageResult.Confidence,
            Rationale = triageResult.Rationale,
            IsFallbackRule = triageResult.IsFallback,
            Status = RecommendationStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };
        await db.AiRecommendations.AddAsync(priorityRec, ct);

        await db.AuditEvents.AddAsync(new AuditEvent
        {
            IsAiRelated = true,
            Action = "AiTriageOutbox",
            EntityType = "AssistanceRequest",
            EntityId = request.Id.ToString(),
            Details = $"Async AI triage via {priorityRec.ModelName}: {priorityRec.SuggestedValue} (score {triageResult.PriorityScore:0}, conf {priorityRec.ConfidenceScore * 100m:F0}%, fallback={priorityRec.IsFallbackRule})",
            NewValue = priorityRec.SuggestedValue,
            TimestampUtc = DateTime.UtcNow
        }, ct);

        // 3. Duplicate Detection (flag only, never delete or auto-merge)
        var duplicateMatches = await duplicateDetector.DetectDuplicatesAsync(request, ct);
        foreach (var dup in duplicateMatches)
        {
            bool exists = await db.DuplicateCandidates.AnyAsync(d =>
                (d.RequestId == request.Id && d.CandidateRequestId == dup.CandidateRequestId) ||
                (d.RequestId == dup.CandidateRequestId && d.CandidateRequestId == request.Id), ct);

            if (!exists)
            {
                await db.DuplicateCandidates.AddAsync(new DuplicateCandidate
                {
                    RequestId = request.Id,
                    CandidateRequestId = dup.CandidateRequestId,
                    SimilarityScore = dup.SimilarityScore,
                    Status = DuplicateStatus.Pending,
                    ReviewedByUserId = null,
                    ReviewedAtUtc = null
                }, ct);
            }
        }

        // 4. Suspicious Request Detection (spam/prompt injection or abnormal counts)
        if (triageResult.IsLikelySpam)
        {
            request.IsFlaggedSuspicious = true;
            request.SuspiciousReason = "Flagged by AI triage as likely spam or prompt injection attempt.";
            db.AssistanceRequests.Update(request);
        }
        else if (request.PeopleAffected > 25 || request.Description.Length < 10)
        {
            request.IsFlaggedSuspicious = true;
            request.SuspiciousReason = "High affected count or abnormally brief description flagged for manual case manager verification.";
            db.AssistanceRequests.Update(request);
        }

        // 5. Enqueue AiRecommendationCreated domain event
        await outbox.EnqueueAsync(
            EventTypes.AiRecommendationCreated,
            new AiRecommendationCreatedEvent(priorityRec.Id, request.Id, priorityRec.SuggestedValue, priorityRec.ConfidenceScore, priorityRec.IsFallbackRule),
            $"AiRecommendationCreated:{priorityRec.Id:N}", ct);

        return (priorityRec, triageResult.PriorityScore);
    }
}
