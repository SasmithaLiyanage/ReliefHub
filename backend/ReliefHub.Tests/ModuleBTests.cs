using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Requests;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services.Requests;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Services;
using Xunit;

namespace ReliefHub.Tests;

public class ModuleBTests
{
    // ==========================================
    // 1. STATE MACHINE TESTS
    // ==========================================

    [Fact]
    public void StateMachine_ValidTransitionSequence_Succeeds()
    {
        var sm = new RequestStateMachine();

        // Allowed: Submitted -> UnderReview -> Verified -> Approved -> Allocated -> Dispatched -> Delivered -> Closed
        sm.ValidateTransition(RequestStatus.Submitted, RequestStatus.UnderReview, UserRole.CaseManager, false);
        sm.ValidateTransition(RequestStatus.UnderReview, RequestStatus.Verified, UserRole.CaseManager, false);
        sm.ValidateTransition(RequestStatus.Verified, RequestStatus.Approved, UserRole.CaseManager, false);
        sm.ValidateTransition(RequestStatus.Approved, RequestStatus.Allocated, UserRole.CaseManager, false);
        sm.ValidateTransition(RequestStatus.Allocated, RequestStatus.Dispatched, UserRole.CaseManager, false);
        sm.ValidateTransition(RequestStatus.Dispatched, RequestStatus.Delivered, UserRole.CaseManager, false);
        sm.ValidateTransition(RequestStatus.Delivered, RequestStatus.Closed, UserRole.EmergencyCoordinator, false);

        var allowedFromSubmitted = sm.GetAllowedTransitions(RequestStatus.Submitted, UserRole.CaseManager, false);
        Assert.Contains(RequestStatus.UnderReview, allowedFromSubmitted);
        Assert.Contains(RequestStatus.Closed, allowedFromSubmitted);
    }

    [Fact]
    public void StateMachine_InvalidTransition_Throws409Conflict()
    {
        var sm = new RequestStateMachine();

        // Cannot move from Delivered back to Submitted
        var ex = Assert.Throws<AppException>(() =>
            sm.ValidateTransition(RequestStatus.Delivered, RequestStatus.Submitted, UserRole.CaseManager, false));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("Invalid request status transition", ex.Message);
    }

    [Fact]
    public void StateMachine_CitizenCanOnlyCancelOwnSubmittedRequest()
    {
        var sm = new RequestStateMachine();

        // Non-owner citizen cannot transition/cancel
        var ex1 = Assert.Throws<AppException>(() =>
            sm.ValidateTransition(RequestStatus.Submitted, RequestStatus.Closed, UserRole.Citizen, isOwner: false));
        Assert.Equal(403, ex1.StatusCode);

        // Owner citizen can close/cancel while in Submitted status
        sm.ValidateTransition(RequestStatus.Submitted, RequestStatus.Closed, UserRole.Citizen, isOwner: true);

        // Owner citizen cannot cancel once request is UnderReview or Dispatched
        var ex2 = Assert.Throws<AppException>(() =>
            sm.ValidateTransition(RequestStatus.UnderReview, RequestStatus.Closed, UserRole.Citizen, isOwner: true));
        Assert.Equal(409, ex2.StatusCode);
    }

    // ==========================================
    // 2. PRIORITY SCORING STRATEGY TESTS
    // ==========================================

    [Fact]
    public void PriorityScoringStrategy_CalculatesScoreWithinRangeWithRationale()
    {
        var strategy = new PriorityScoringStrategy();
        var context = new PriorityScoringContext(
            DeclaredPriority: Priority.High,
            PeopleAffected: 4,
            HasElderly: true,
            HasChildren: true,
            HasDisabledMember: false,
            Category: RequestCategory.Food,
            CreatedAtUtc: DateTime.UtcNow.AddHours(-12));

        var result = strategy.CalculateScore(context);

        Assert.InRange(result.Score, 0, 100);
        Assert.NotNull(result.Rationale);
        Assert.Contains("Declared priority", result.Rationale);
        Assert.Contains("elderly", result.Rationale);
        Assert.Contains("children", result.Rationale);
    }

    [Fact]
    public void PriorityScoringStrategy_CriticalAndHighVulnerability_YieldsHigherScoreThanLow()
    {
        var strategy = new PriorityScoringStrategy();

        var criticalContext = new PriorityScoringContext(
            DeclaredPriority: Priority.Critical,
            PeopleAffected: 8,
            HasElderly: true,
            HasChildren: true,
            HasDisabledMember: true,
            Category: RequestCategory.Medical,
            CreatedAtUtc: DateTime.UtcNow.AddDays(-2));

        var lowContext = new PriorityScoringContext(
            DeclaredPriority: Priority.Low,
            PeopleAffected: 1,
            HasElderly: false,
            HasChildren: false,
            HasDisabledMember: false,
            Category: RequestCategory.Other,
            CreatedAtUtc: DateTime.UtcNow);

        var critResult = strategy.CalculateScore(criticalContext);
        var lowResult = strategy.CalculateScore(lowContext);

        Assert.True(critResult.Score > lowResult.Score, $"Critical score ({critResult.Score}) should be > low score ({lowResult.Score})");
        Assert.True(critResult.Score >= 70, $"Expected critical score to be >= 70, got {critResult.Score}");
        Assert.Equal(Priority.Critical, critResult.RecommendedPriority);
    }

    // ==========================================
    // 3. DUPLICATE DETECTOR TESTS
    // ==========================================

    [Fact]
    public async Task DuplicateDetector_SimilarDescriptionSameCategoryNearLocation_DetectsDuplicate()
    {
        var mockRepo = new Mock<IAssistanceRequestRepository>();
        var existingCandidate = new AssistanceRequest
        {
            Id = Guid.NewGuid(),
            Category = RequestCategory.Food,
            Title = "Need urgent dry rations for 4 family members in Colombo",
            Description = "We are stranded with flood water and have no food or drinking water left.",
            Latitude = 6.9271m,
            Longitude = 79.8612m,
            CreatedAtUtc = DateTime.UtcNow.AddHours(-2)
        };

        mockRepo.Setup(r => r.GetPotentialDuplicatesAsync(
                It.IsAny<Guid>(), RequestCategory.Food, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AssistanceRequest> { existingCandidate });

        var detector = new DuplicateDetector(mockRepo.Object, threshold: 0.70m);

        var incoming = new AssistanceRequest
        {
            Id = Guid.NewGuid(),
            Category = RequestCategory.Food,
            Title = "Urgent food and water for 4 members in Colombo",
            Description = "Stranded due to flood water, no food and drinking water left for family.",
            Latitude = 6.9280m,
            Longitude = 79.8615m,
            CreatedAtUtc = DateTime.UtcNow
        };

        var duplicates = await detector.DetectDuplicatesAsync(incoming);

        Assert.NotEmpty(duplicates);
        var match = duplicates[0];
        Assert.Equal(existingCandidate.Id, match.CandidateRequestId);
        Assert.True(match.SimilarityScore >= 0.70m, $"Expected similarity >= 0.70, got {match.SimilarityScore}");
        Assert.Contains("Description", match.MatchedFields);
    }

    [Fact]
    public async Task DuplicateDetector_DistantLocation_DoesNotFlagDuplicate()
    {
        var mockRepo = new Mock<IAssistanceRequestRepository>();
        var existingCandidate = new AssistanceRequest
        {
            Id = Guid.NewGuid(),
            Category = RequestCategory.Food,
            Title = "Food supply needed in Colombo",
            Description = "Family stranded in flood water need dry rations.",
            Latitude = 6.9271m,
            Longitude = 79.8612m,
            CreatedAtUtc = DateTime.UtcNow
        };

        mockRepo.Setup(r => r.GetPotentialDuplicatesAsync(
                It.IsAny<Guid>(), RequestCategory.Food, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AssistanceRequest> { existingCandidate });

        var detector = new DuplicateDetector(mockRepo.Object, threshold: 0.70m);

        // Kandy location is ~100 km away from Colombo
        var distant = new AssistanceRequest
        {
            Id = Guid.NewGuid(),
            Category = RequestCategory.Food,
            Title = "Medical check in Kandy",
            Description = "Patient in Kandy hospital requires routine scheduled blood pressure monitoring.",
            Latitude = 7.2906m,
            Longitude = 80.6337m,
            CreatedAtUtc = DateTime.UtcNow
        };

        var duplicates = await detector.DetectDuplicatesAsync(distant);

        Assert.Empty(duplicates);
    }

    // ==========================================
    // 4. ASSISTANCE REQUEST SERVICE TESTS
    // ==========================================

    [Fact]
    public async Task CreateRequest_IdempotencyKey_ReturnsExistingRequestWithoutInserting()
    {
        var reqRepo = new Mock<IAssistanceRequestRepository>();
        var evRepo = new Mock<IRequestEvidenceRepository>();
        var histRepo = new Mock<IRequestHistoryRepository>();
        var dupRepo = new Mock<IDuplicateCandidateRepository>();
        var aiRepo = new Mock<IAiRecommendationRepository>();
        var decisionRepo = new Mock<IHumanDecisionRepository>();
        var feedbackRepo = new Mock<IAssistanceFeedbackRepository>();
        var userRepo = new Mock<IUserRepository>();
        var fileStorage = new Mock<IFileStorageService>();
        var stateMachine = new RequestStateMachine();
        var outbox = new Mock<IOutbox>();
        var audit = new Mock<IAuditService>();
        var uow = new Mock<IUnitOfWork>();

        var existingReq = new AssistanceRequest
        {
            Id = Guid.NewGuid(),
            ReferenceNumber = "REQ-EXISTING-001",
            IdempotencyKey = "key-repeat-123",
            Title = "Existing request",
            Category = RequestCategory.Food,
            Status = RequestStatus.Submitted,
            RequesterUserId = Guid.NewGuid()
        };

        reqRepo.Setup(r => r.GetByIdempotencyKeyAsync("key-repeat-123", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingReq);
        histRepo.Setup(h => h.GetByRequestIdAsync(existingReq.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequestHistory>());
        evRepo.Setup(e => e.GetByRequestIdAsync(existingReq.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequestEvidence>());

        var service = new AssistanceRequestService(
            reqRepo.Object, evRepo.Object, histRepo.Object, dupRepo.Object,
            aiRepo.Object, decisionRepo.Object, feedbackRepo.Object, userRepo.Object,
            fileStorage.Object, stateMachine, outbox.Object, audit.Object, uow.Object);

        var dto = new CreateAssistanceRequestDto
        {
            Category = "food",
            Priority = "medium",
            Title = "New Title Attempt",
            Description = "Testing idempotency behavior",
            Location = new GeoLocation(6.9271m, 79.8612m, "Colombo", "Western", "Main Street")
        };

        var result = await service.CreateAsync(dto, existingReq.RequesterUserId, "key-repeat-123");

        Assert.Equal(existingReq.Id, result.Id);
        Assert.Equal("REQ-EXISTING-001", result.ReferenceNumber);
        reqRepo.Verify(r => r.AddAsync(It.IsAny<AssistanceRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateRequest_NewRequest_GeneratesReferenceNumberAndEnqueuesOutboxEvent()
    {
        var reqRepo = new Mock<IAssistanceRequestRepository>();
        var evRepo = new Mock<IRequestEvidenceRepository>();
        var histRepo = new Mock<IRequestHistoryRepository>();
        var dupRepo = new Mock<IDuplicateCandidateRepository>();
        var aiRepo = new Mock<IAiRecommendationRepository>();
        var decisionRepo = new Mock<IHumanDecisionRepository>();
        var feedbackRepo = new Mock<IAssistanceFeedbackRepository>();
        var userRepo = new Mock<IUserRepository>();
        var fileStorage = new Mock<IFileStorageService>();
        var stateMachine = new RequestStateMachine();
        var outbox = new Mock<IOutbox>();
        var audit = new Mock<IAuditService>();
        var uow = new Mock<IUnitOfWork>();

        reqRepo.Setup(r => r.GetByIdempotencyKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AssistanceRequest?)null);
        reqRepo.Setup(r => r.GenerateReferenceNumberAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync("REQ-2026-000042");
        reqRepo.Setup(r => r.GetDefaultCrisisEventIdAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Guid.NewGuid());

        AssistanceRequest? savedRequest = null;
        reqRepo.Setup(r => r.AddAsync(It.IsAny<AssistanceRequest>(), It.IsAny<CancellationToken>()))
            .Callback<AssistanceRequest, CancellationToken>((r, _) => savedRequest = r)
            .Returns(Task.CompletedTask);

        histRepo.Setup(h => h.GetByRequestIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequestHistory>());
        evRepo.Setup(e => e.GetByRequestIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RequestEvidence>());

        var service = new AssistanceRequestService(
            reqRepo.Object, evRepo.Object, histRepo.Object, dupRepo.Object,
            aiRepo.Object, decisionRepo.Object, feedbackRepo.Object, userRepo.Object,
            fileStorage.Object, stateMachine, outbox.Object, audit.Object, uow.Object);

        var requesterId = Guid.NewGuid();
        var dto = new CreateAssistanceRequestDto
        {
            Category = "food",
            Priority = "high",
            Title = "Urgent Flood Supplies",
            Description = "Need food and water for 4 people in Kelaniya.",
            HouseholdSize = 4,
            Location = new GeoLocation(6.9536m, 79.9176m, "Gampaha", "Western", "Kelaniya River Road")
        };

        var result = await service.CreateAsync(dto, requesterId, "fresh-key-456");

        Assert.NotNull(result);
        Assert.Equal("REQ-2026-000042", result.ReferenceNumber);
        Assert.Equal("submitted", result.Status.ToLowerInvariant());
        Assert.NotNull(savedRequest);
        Assert.Equal(requesterId, savedRequest.RequesterUserId);

        histRepo.Verify(h => h.AddAsync(It.IsAny<RequestHistory>(), It.IsAny<CancellationToken>()), Times.Once);
        outbox.Verify(o => o.EnqueueAsync("RequestSubmitted", It.IsAny<object>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ==========================================
    // 5. AI DECISION SERVICE (HITL) TESTS
    // ==========================================

    [Fact]
    public async Task AiDecisionService_Approve_AppliesRecommendationAndMutatesRequest()
    {
        var aiRepo = new Mock<IAiRecommendationRepository>();
        var decisionRepo = new Mock<IHumanDecisionRepository>();
        var reqRepo = new Mock<IAssistanceRequestRepository>();
        var auditRepo = new Mock<IAuditEventRepository>();
        var audit = new Mock<IAuditService>();
        var outbox = new Mock<IOutbox>();
        var uow = new Mock<IUnitOfWork>();

        var requestId = Guid.NewGuid();
        var recId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var request = new AssistanceRequest
        {
            Id = requestId,
            ReferenceNumber = "REQ-001",
            Priority = Priority.Low,
            DeclaredPriority = Priority.Medium,
            Status = RequestStatus.Submitted
        };

        var recommendation = new AiRecommendation
        {
            Id = recId,
            RequestId = requestId,
            Type = AiRecommendationType.Priority,
            Status = RecommendationStatus.Pending,
            SuggestedValue = "high",
            ConfidenceScore = 0.88m,
            OutputJson = "{\"urgencyScore\":88}",
            Rationale = "Elderly person trapped in flooded house.",
            ModelName = "GeminiFlash",
            ModelVersion = "2.0"
        };

        aiRepo.Setup(r => r.GetByIdAsync(recId, It.IsAny<CancellationToken>())).ReturnsAsync(recommendation);
        reqRepo.Setup(r => r.GetByIdAsync(requestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);

        var service = new AiDecisionService(aiRepo.Object, decisionRepo.Object, reqRepo.Object, auditRepo.Object, audit.Object, Mock.Of<IAiProvider>(), outbox.Object, uow.Object);

        var dto = new DecisionRequestDto
        {
            Decision = "approve",
            Reason = "Agree with high priority based on flooded house condition"
        };

        var result = await service.MakeDecisionAsync(recId, dto, userId, "Staff Member", UserRole.CaseManager);

        Assert.Equal("approve", result.Action, ignoreCase: true);
        Assert.Equal(RecommendationStatus.Approved, recommendation.Status);
        Assert.Equal(Priority.High, request.Priority);
        Assert.Equal(88m, request.PriorityScore);

        decisionRepo.Verify(d => d.AddAsync(It.IsAny<HumanDecision>(), It.IsAny<CancellationToken>()), Times.Once);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AiDecisionService_CriticalRecommendation_RequiresEmergencyCoordinator()
    {
        var aiRepo = new Mock<IAiRecommendationRepository>();
        var decisionRepo = new Mock<IHumanDecisionRepository>();
        var reqRepo = new Mock<IAssistanceRequestRepository>();
        var auditRepo = new Mock<IAuditEventRepository>();
        var audit = new Mock<IAuditService>();
        var outbox = new Mock<IOutbox>();
        var uow = new Mock<IUnitOfWork>();

        var recId = Guid.NewGuid();
        var recommendation = new AiRecommendation
        {
            Id = recId,
            Type = AiRecommendationType.Priority,
            Status = RecommendationStatus.Pending,
            SuggestedValue = "critical", // Critical priority suggested
            RequestId = Guid.NewGuid()
        };

        aiRepo.Setup(r => r.GetByIdAsync(recId, It.IsAny<CancellationToken>())).ReturnsAsync(recommendation);
        reqRepo.Setup(r => r.GetByIdAsync(recommendation.RequestId.Value, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistanceRequest { Id = recommendation.RequestId.Value, Priority = Priority.Medium });

        var service = new AiDecisionService(aiRepo.Object, decisionRepo.Object, reqRepo.Object, auditRepo.Object, audit.Object, Mock.Of<IAiProvider>(), outbox.Object, uow.Object);

        var dto = new DecisionRequestDto
        {
            Decision = "approve",
            Reason = "Attempting critical approval"
        };

        // CaseManager is NOT authorized for critical AI decisions; requires EmergencyCoordinator
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.MakeDecisionAsync(recId, dto, Guid.NewGuid(), "Case Manager", UserRole.CaseManager));

        Assert.Equal(403, ex.StatusCode);
        Assert.Contains("Emergency Coordinator", ex.Message);
    }

    [Fact]
    public async Task AiDecisionService_Reject_DoesNotMutateRequestPriority()
    {
        var aiRepo = new Mock<IAiRecommendationRepository>();
        var decisionRepo = new Mock<IHumanDecisionRepository>();
        var reqRepo = new Mock<IAssistanceRequestRepository>();
        var auditRepo = new Mock<IAuditEventRepository>();
        var audit = new Mock<IAuditService>();
        var outbox = new Mock<IOutbox>();
        var uow = new Mock<IUnitOfWork>();

        var recId = Guid.NewGuid();
        var requestId = Guid.NewGuid();

        var request = new AssistanceRequest
        {
            Id = requestId,
            Priority = Priority.Low,
            Status = RequestStatus.UnderReview
        };

        var recommendation = new AiRecommendation
        {
            Id = recId,
            RequestId = requestId,
            Type = AiRecommendationType.Priority,
            Status = RecommendationStatus.Pending,
            SuggestedValue = "high",
            ConfidenceScore = 0.70m,
            Rationale = "Predicted high need",
            ModelName = "GeminiFlash",
            ModelVersion = "2.0"
        };

        aiRepo.Setup(r => r.GetByIdAsync(recId, It.IsAny<CancellationToken>())).ReturnsAsync(recommendation);
        reqRepo.Setup(r => r.GetByIdAsync(requestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);

        var service = new AiDecisionService(aiRepo.Object, decisionRepo.Object, reqRepo.Object, auditRepo.Object, audit.Object, Mock.Of<IAiProvider>(), outbox.Object, uow.Object);

        var dto = new DecisionRequestDto
        {
            Decision = "reject",
            Reason = "Direct call confirmed needs already fulfilled by local community"
        };

        var result = await service.MakeDecisionAsync(recId, dto, Guid.NewGuid(), "Case Manager", UserRole.CaseManager);

        Assert.Equal("reject", result.Action, ignoreCase: true);
        Assert.Equal(RecommendationStatus.Rejected, recommendation.Status);
        Assert.Equal(Priority.Low, request.Priority); // Request was NOT changed
    }

    // ==========================================
    // 6. AI PROVIDER FALLBACK TESTS
    // ==========================================

    [Fact]
    public async Task CompositeAiProvider_FallsBackToRuleBased_WhenLlmThrows()
    {
        var mockLlm = new Mock<IAiProvider>();
        var ruleBased = new RuleBasedAiProvider();

        // Simulate external LLM timeout / network outage
        mockLlm.Setup(l => l.AnalyzeRequestAsync(It.IsAny<AiTriageInput>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("External LLM API timed out."));

        var composite = new CompositeAiProvider(mockLlm.Object, ruleBased);

        var input = new AiTriageInput(
            Category: "food",
            DeclaredUrgency: "high",
            PeopleAffected: 6,
            District: "Colombo",
            DescriptionCleaned: "infant baby formula needed urgently for newborn");

        var result = await composite.AnalyzeRequestAsync(input);

        Assert.NotNull(result);
        Assert.True(result.IsFallback, "Expected IsFallback to be true when LLM fails");
        Assert.Equal("food", result.RecommendedCategory);
        Assert.True(result.PriorityScore >= 80, $"Expected score >= 80, got {result.PriorityScore}");
        Assert.Contains("Deterministic rule match", result.Rationale);
    }
}
