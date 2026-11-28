using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Requests;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Requests;

/// <summary>
/// Application service implementing humanitarian assistance request lifecycle,
/// file attachment validation, and workflow state machine transitions.
/// </summary>
public class AssistanceRequestService : IAssistanceRequestService
{
    private readonly IAssistanceRequestRepository _requestRepo;
    private readonly IRequestEvidenceRepository _evidenceRepo;
    private readonly IRequestHistoryRepository _historyRepo;
    private readonly IDuplicateCandidateRepository _duplicateRepo;
    private readonly IAiRecommendationRepository _aiRepo;
    private readonly IHumanDecisionRepository _decisionRepo;
    private readonly IAssistanceFeedbackRepository _feedbackRepo;
    private readonly IUserRepository _userRepo;
    private readonly IFileStorageService _fileStorage;
    private readonly IRequestStateMachine _stateMachine;
    private readonly IOutbox _outbox;
    private readonly IAuditService _auditService;
    private readonly IUnitOfWork _uow;

    public AssistanceRequestService(
        IAssistanceRequestRepository requestRepo,
        IRequestEvidenceRepository evidenceRepo,
        IRequestHistoryRepository historyRepo,
        IDuplicateCandidateRepository duplicateRepo,
        IAiRecommendationRepository aiRepo,
        IHumanDecisionRepository decisionRepo,
        IAssistanceFeedbackRepository feedbackRepo,
        IUserRepository userRepo,
        IFileStorageService fileStorage,
        IRequestStateMachine stateMachine,
        IOutbox outbox,
        IAuditService auditService,
        IUnitOfWork uow)
    {
        _requestRepo = requestRepo;
        _evidenceRepo = evidenceRepo;
        _historyRepo = historyRepo;
        _duplicateRepo = duplicateRepo;
        _aiRepo = aiRepo;
        _decisionRepo = decisionRepo;
        _feedbackRepo = feedbackRepo;
        _userRepo = userRepo;
        _fileStorage = fileStorage;
        _stateMachine = stateMachine;
        _outbox = outbox;
        _auditService = auditService;
        _uow = uow;
    }

    public async Task<AssistanceRequestDto> CreateAsync(
        CreateAssistanceRequestDto dto,
        Guid requesterUserId,
        string? idempotencyKey,
        CancellationToken ct = default)
    {
        // 1. Check idempotency: Return existing request if key is repeated
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await _requestRepo.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (existing != null)
            {
                return await MapToDtoAsync(existing, ct);
            }
        }

        // 2. Validate enum conversions
        if (!Enum.TryParse<RequestCategory>(dto.Category, true, out var category))
        {
            category = RequestCategory.Food;
        }

        if (!Enum.TryParse<Priority>(dto.Priority, true, out var priority))
        {
            priority = Priority.Medium;
        }

        // 3. Resolve CrisisEventId (auto-select active event if not supplied)
        var crisisEventId = dto.CrisisEventId.HasValue && dto.CrisisEventId.Value != Guid.Empty
            ? dto.CrisisEventId.Value
            : await _requestRepo.GetDefaultCrisisEventIdAsync(dto.Location.District, ct);

        if (crisisEventId == Guid.Empty)
        {
            throw new AppException(400, "No active crisis event is available to associate with this request.");
        }

        // 4. Generate reference number e.g. REQ-2026-000123
        var refNumber = await _requestRepo.GenerateReferenceNumberAsync(ct);

        var request = new AssistanceRequest
        {
            ReferenceNumber = refNumber,
            RequesterUserId = requesterUserId,
            HouseholdProfileId = dto.HouseholdId,
            CrisisEventId = crisisEventId,
            Category = category,
            Priority = priority,
            DeclaredPriority = priority,
            Title = !string.IsNullOrWhiteSpace(dto.Title) ? dto.Title : $"{category} Assistance Request",
            Description = dto.Description,
            AddressText = dto.Location.Address ?? (dto.Location.District ?? "Unknown location"),
            District = dto.Location.District ?? "Colombo",
            Province = dto.Location.Province ?? "Western",
            Latitude = dto.Location.Lat != 0 ? dto.Location.Lat : null,
            Longitude = dto.Location.Lng != 0 ? dto.Location.Lng : null,
            PeopleAffected = dto.HouseholdSize ?? 1,
            HouseholdSize = dto.HouseholdSize ?? 1,
            SpecialNeedsJson = dto.SpecialNeeds != null && dto.SpecialNeeds.Count > 0 ? JsonSerializer.Serialize(dto.SpecialNeeds) : "[]",
            Status = RequestStatus.Submitted,
            IdempotencyKey = idempotencyKey,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        await _requestRepo.AddAsync(request, ct);

        // 4. Record initial history entry
        var initialHistory = new RequestHistory
        {
            RequestId = request.Id,
            FromStatus = null,
            ToStatus = RequestStatus.Submitted,
            ChangedByUserId = requesterUserId,
            Note = "Request submitted via citizen portal.",
            TimestampUtc = DateTime.UtcNow
        };
        await _historyRepo.AddAsync(initialHistory, ct);

        // 5. Enqueue RequestSubmitted domain event via IOutbox for async triage
        var submittedEvent = new RequestSubmittedEvent(
            request.Id,
            request.ReferenceNumber,
            request.CrisisEventId,
            request.RequesterUserId,
            category.ToString().ToLowerInvariant(),
            priority.ToString().ToLowerInvariant(),
            request.Latitude,
            request.Longitude,
            request.Description,
            request.PeopleAffected,
            request.HouseholdProfileId);

        await _outbox.EnqueueAsync(EventTypes.RequestSubmitted, submittedEvent, idempotencyKey, ct);

        // 6. Audit log
        await _auditService.LogAsync(
            requesterUserId, "CreateRequest", "AssistanceRequest", request.Id.ToString(),
            $"Created request {request.ReferenceNumber} ({category})", null, ct);

        // 7. Atomic transaction commit
        await _uow.SaveChangesAsync(ct);

        return await MapToDtoAsync(request, ct);
    }

    public async Task<EvidenceDto> UploadEvidenceAsync(
        Guid requestId,
        Stream fileStream,
        string fileName,
        string contentType,
        long sizeBytes,
        Guid userId,
        UserRole role,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(requestId, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        if (role == UserRole.Citizen && request.RequesterUserId != userId)
        {
            throw new AppException(403, "Access denied. You can only attach evidence to your own request.");
        }

        // Save file (validates magic bytes, sha256, stores outside wwwroot)
        var saveResult = await _fileStorage.SaveEvidenceAsync(fileStream, fileName, contentType, sizeBytes, ct);

        var evidence = new RequestEvidence
        {
            RequestId = requestId,
            OriginalFileName = fileName,
            StoredFileName = saveResult.StoredFileName,
            ContentType = contentType,
            SizeBytes = saveResult.SizeBytes,
            Sha256 = saveResult.Sha256,
            UploadedAtUtc = DateTime.UtcNow
        };

        await _evidenceRepo.AddAsync(evidence, ct);

        await _auditService.LogAsync(
            userId, "UploadEvidence", "RequestEvidence", evidence.Id.ToString(),
            $"Uploaded {fileName} ({saveResult.SizeBytes} bytes, SHA256: {saveResult.Sha256}) for request {request.ReferenceNumber}", null, ct);

        await _uow.SaveChangesAsync(ct);

        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        string fileType = (ext == ".jpg" || ext == ".jpeg" || ext == ".png") ? "image" : "document";

        return new EvidenceDto(
            evidence.Id,
            fileType,
            $"/api/requests/{requestId}/evidence/{evidence.Id}",
            fileType == "image" ? $"/api/requests/{requestId}/evidence/{evidence.Id}" : null,
            fileName,
            evidence.UploadedAtUtc);
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> DownloadEvidenceAsync(
        Guid requestId,
        Guid evidenceId,
        Guid userId,
        UserRole role,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(requestId, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        if (role == UserRole.Citizen && request.RequesterUserId != userId)
        {
            throw new AppException(403, "Access denied to download evidence for this request.");
        }

        var evidence = await _evidenceRepo.GetByIdAsync(evidenceId, ct)
            ?? throw new AppException(404, "Evidence file not found.");

        if (evidence.RequestId != requestId)
        {
            throw new AppException(400, "Evidence file does not match request.");
        }

        return await _fileStorage.GetEvidenceFileAsync(evidence.StoredFileName, evidence.ContentType, evidence.OriginalFileName, ct);
    }

    public async Task<AssistanceRequestDto> GetByIdAsync(Guid id, Guid userId, UserRole role, CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        if (role == UserRole.Citizen && request.RequesterUserId != userId)
        {
            throw new AppException(403, "Access denied to request.");
        }

        return await MapToDtoAsync(request, ct);
    }

    public async Task<AssistanceRequestDto> GetByReferenceNumberAsync(string refNumber, Guid userId, UserRole role, CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByReferenceNumberAsync(refNumber, ct)
            ?? throw new AppException(404, $"Request '{refNumber}' not found.");

        if (role == UserRole.Citizen && request.RequesterUserId != userId)
        {
            throw new AppException(403, "Access denied to request.");
        }

        return await MapToDtoAsync(request, ct);
    }

    public async Task<IReadOnlyList<AssistanceRequestDto>> GetMineAsync(Guid userId, CancellationToken ct = default)
    {
        var requests = await _requestRepo.GetByRequesterUserIdAsync(userId, ct);
        var dtos = new List<AssistanceRequestDto>(requests.Count);
        foreach (var r in requests)
        {
            dtos.Add(await MapToDtoAsync(r, ct));
        }
        return dtos;
    }

    public async Task<PagedResult<AssistanceRequestDto>> ListAsync(RequestFilterParams filters, CancellationToken ct = default)
    {
        RequestStatus? status = null;
        if (!string.IsNullOrWhiteSpace(filters.Status) && Enum.TryParse<RequestStatus>(filters.Status, true, out var parsedStatus))
        {
            status = parsedStatus;
        }

        RequestCategory? category = null;
        if (!string.IsNullOrWhiteSpace(filters.Category) && Enum.TryParse<RequestCategory>(filters.Category, true, out var parsedCat))
        {
            category = parsedCat;
        }

        Priority? priority = null;
        if (!string.IsNullOrWhiteSpace(filters.Urgency) && Enum.TryParse<Priority>(filters.Urgency, true, out var parsedPrio))
        {
            priority = parsedPrio;
        }

        var (items, totalCount) = await _requestRepo.ListAsync(
            filters.CrisisEventId,
            status,
            category,
            priority,
            filters.OperationalAreaId,
            filters.Search,
            filters.Overdue,
            filters.Suspicious,
            filters.Page,
            filters.PageSize,
            filters.SortBy,
            filters.SortDescending,
            ct);

        var dtos = new List<AssistanceRequestDto>(items.Count);
        foreach (var r in items)
        {
            dtos.Add(await MapToDtoAsync(r, ct));
        }

        return new PagedResult<AssistanceRequestDto>(dtos, totalCount, filters.Page, filters.PageSize);
    }

    public async Task<AssistanceRequestDto> UpdateStatusAsync(
        Guid id,
        UpdateStatusDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        if (!Enum.TryParse<RequestStatus>(dto.Status, true, out var targetStatus))
        {
            throw new AppException(400, $"Invalid status: {dto.Status}");
        }

        bool isOwner = request.RequesterUserId == actorId;
        _stateMachine.ValidateTransition(request.Status, targetStatus, actorRole, isOwner);

        var prevStatus = request.Status;
        request.Status = targetStatus;
        if (!string.IsNullOrWhiteSpace(dto.Priority) && Enum.TryParse<Priority>(dto.Priority, true, out var newPriority))
        {
            request.Priority = newPriority;
            request.PriorityScore = newPriority switch
            {
                Priority.Critical => 92m,
                Priority.High => 72m,
                Priority.Medium => 48m,
                _ => 22m
            };
        }
        request.UpdatedAtUtc = DateTime.UtcNow;
        if (targetStatus == RequestStatus.Closed || targetStatus == RequestStatus.Delivered)
        {
            request.ClosedAtUtc = DateTime.UtcNow;
        }

        await _requestRepo.UpdateAsync(request, ct);

        var history = new RequestHistory
        {
            RequestId = request.Id,
            FromStatus = prevStatus,
            ToStatus = targetStatus,
            ChangedByUserId = actorId,
            Note = dto.Note ?? $"Status transitioned to {targetStatus}",
            TimestampUtc = DateTime.UtcNow
        };
        await _historyRepo.AddAsync(history, ct);

        await _outbox.EnqueueAsync(
            EventTypes.RequestStatusChanged,
            new RequestStatusChangedEvent(request.Id, prevStatus.ToString(), targetStatus.ToString(), actorId, dto.Note),
            null, ct);

        await _auditService.LogAsync(
            actorId, "UpdateStatus", "AssistanceRequest", request.Id.ToString(),
            $"Status changed from {prevStatus} to {targetStatus}. Note: {dto.Note}", null, ct);

        await _uow.SaveChangesAsync(ct);

        return await MapToDtoAsync(request, ct);
    }

    public async Task<AssistanceRequestDto> AssignAsync(
        Guid id,
        AssignRequestDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        if (actorRole != UserRole.CaseManager && actorRole != UserRole.EmergencyCoordinator && actorRole != UserRole.SystemAdmin)
        {
            throw new AppException(403, "Only Case Managers or Coordinators can assign requests.");
        }

        var prevStatus = request.Status;
        if (request.Status == RequestStatus.Submitted || request.Status == RequestStatus.UnderReview)
        {
            request.Status = RequestStatus.Verified;
        }

        request.AssignedCaseManagerId = dto.UserId ?? actorId;
        if (!string.IsNullOrWhiteSpace(dto.Team))
        {
            request.AssignedTeam = dto.Team;
        }
        request.UpdatedAtUtc = DateTime.UtcNow;

        await _requestRepo.UpdateAsync(request, ct);

        var history = new RequestHistory
        {
            RequestId = request.Id,
            FromStatus = prevStatus,
            ToStatus = request.Status,
            ChangedByUserId = actorId,
            Note = dto.Note ?? $"Assigned to user {request.AssignedCaseManagerId} (Team: {dto.Team ?? "Default"})",
            TimestampUtc = DateTime.UtcNow
        };
        await _historyRepo.AddAsync(history, ct);

        await _auditService.LogAsync(
            actorId, "AssignRequest", "AssistanceRequest", request.Id.ToString(),
            $"Assigned to {request.AssignedCaseManagerId}. Note: {dto.Note}", null, ct);

        await _uow.SaveChangesAsync(ct);

        return await MapToDtoAsync(request, ct);
    }

    public async Task<AssistanceRequestDto> EscalateAsync(
        Guid id,
        EscalateRequestDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        _stateMachine.ValidateTransition(request.Status, RequestStatus.Escalated, actorRole, isOwner: false);

        var prevStatus = request.Status;
        request.Status = RequestStatus.Escalated;
        request.Priority = Priority.Critical;
        request.DeclaredPriority = Priority.Critical;
        request.PriorityScore = Math.Max(request.PriorityScore ?? 0m, 95.00m);
        request.UpdatedAtUtc = DateTime.UtcNow;

        await _requestRepo.UpdateAsync(request, ct);

        var history = new RequestHistory
        {
            RequestId = request.Id,
            FromStatus = prevStatus,
            ToStatus = RequestStatus.Escalated,
            ChangedByUserId = actorId,
            Note = dto.Note ?? "Escalated to Emergency Coordinator due to critical priority.",
            TimestampUtc = DateTime.UtcNow
        };
        await _historyRepo.AddAsync(history, ct);

        await _outbox.EnqueueAsync(
            EventTypes.RequestStatusChanged,
            new RequestStatusChangedEvent(request.Id, prevStatus.ToString(), RequestStatus.Escalated.ToString(), actorId, dto.Note),
            null, ct);

        await _auditService.LogAsync(
            actorId, "EscalateRequest", "AssistanceRequest", request.Id.ToString(),
            $"Escalated to Critical. Note: {dto.Note}", null, ct);

        await _uow.SaveChangesAsync(ct);

        return await MapToDtoAsync(request, ct);
    }

    public async Task<AssistanceRequestDto> MergeAsync(
        Guid id,
        MergeRequestDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        // Critical action: strictly requires EmergencyCoordinator
        if (actorRole != UserRole.EmergencyCoordinator && actorRole != UserRole.SystemAdmin)
        {
            throw new AppException(403, "Merging requests is a critical action requiring EmergencyCoordinator authority.");
        }

        var sourceRequest = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Source assistance request not found.");

        var targetRequest = await _requestRepo.GetByIdAsync(dto.TargetRequestId, ct)
            ?? throw new AppException(404, "Target assistance request not found.");

        if (sourceRequest.Id == targetRequest.Id)
        {
            throw new AppException(400, "Cannot merge a request into itself.");
        }

        _stateMachine.ValidateTransition(sourceRequest.Status, RequestStatus.Merged, actorRole, isOwner: false);

        var prevStatus = sourceRequest.Status;
        sourceRequest.Status = RequestStatus.Merged;
        sourceRequest.DuplicateOfRequestId = targetRequest.Id;
        sourceRequest.MergedIntoRequestId = targetRequest.Id;
        sourceRequest.ClosedAtUtc = DateTime.UtcNow;
        sourceRequest.UpdatedAtUtc = DateTime.UtcNow;

        await _requestRepo.UpdateAsync(sourceRequest, ct);

        // Update any existing duplicate candidate entry to ConfirmedDuplicate
        var candidatePair = await _duplicateRepo.GetPairAsync(sourceRequest.Id, targetRequest.Id, ct)
                         ?? await _duplicateRepo.GetPairAsync(targetRequest.Id, sourceRequest.Id, ct);
        if (candidatePair != null)
        {
            candidatePair.Status = DuplicateStatus.ConfirmedDuplicate;
            candidatePair.ReviewedByUserId = actorId;
            candidatePair.ReviewedAtUtc = DateTime.UtcNow;
            await _duplicateRepo.UpdateAsync(candidatePair, ct);
        }

        // Add history records
        await _historyRepo.AddAsync(new RequestHistory
        {
            RequestId = sourceRequest.Id,
            FromStatus = prevStatus,
            ToStatus = RequestStatus.Merged,
            ChangedByUserId = actorId,
            Note = $"Merged into primary request {targetRequest.ReferenceNumber}. Reason: {dto.Reason}",
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _historyRepo.AddAsync(new RequestHistory
        {
            RequestId = targetRequest.Id,
            FromStatus = targetRequest.Status,
            ToStatus = targetRequest.Status,
            ChangedByUserId = actorId,
            Note = $"Merged duplicate request {sourceRequest.ReferenceNumber} into this request. Reason: {dto.Reason}",
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _auditService.LogAsync(
            actorId, "MergeRequest", "AssistanceRequest", sourceRequest.Id.ToString(),
            $"Merged request {sourceRequest.ReferenceNumber} into {targetRequest.ReferenceNumber}. Reason: {dto.Reason}", null, ct);

        await _uow.SaveChangesAsync(ct);

        return await MapToDtoAsync(sourceRequest, ct);
    }

    public async Task<AssistanceRequestDto> CloseAsync(
        Guid id,
        string? note,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        bool isOwner = request.RequesterUserId == actorId;
        _stateMachine.ValidateTransition(request.Status, RequestStatus.Closed, actorRole, isOwner);

        var prevStatus = request.Status;
        request.Status = RequestStatus.Closed;
        request.ClosedAtUtc = DateTime.UtcNow;
        request.UpdatedAtUtc = DateTime.UtcNow;

        await _requestRepo.UpdateAsync(request, ct);

        await _historyRepo.AddAsync(new RequestHistory
        {
            RequestId = request.Id,
            FromStatus = prevStatus,
            ToStatus = RequestStatus.Closed,
            ChangedByUserId = actorId,
            Note = note ?? "Request closed.",
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _auditService.LogAsync(
            actorId, "CloseRequest", "AssistanceRequest", request.Id.ToString(),
            $"Closed request {request.ReferenceNumber}. Note: {note}", null, ct);

        await _uow.SaveChangesAsync(ct);

        return await MapToDtoAsync(request, ct);
    }

    public async Task<AssistanceRequestDto> RejectAsync(
        Guid id,
        string? note,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        bool isOwner = request.RequesterUserId == actorId;
        _stateMachine.ValidateTransition(request.Status, RequestStatus.Rejected, actorRole, isOwner);

        var prevStatus = request.Status;
        request.Status = RequestStatus.Rejected;
        request.ClosedAtUtc = DateTime.UtcNow;
        request.UpdatedAtUtc = DateTime.UtcNow;

        await _requestRepo.UpdateAsync(request, ct);

        await _historyRepo.AddAsync(new RequestHistory
        {
            RequestId = request.Id,
            FromStatus = prevStatus,
            ToStatus = RequestStatus.Rejected,
            ChangedByUserId = actorId,
            Note = note ?? "Request rejected.",
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _auditService.LogAsync(
            actorId, "RejectRequest", "AssistanceRequest", request.Id.ToString(),
            $"Rejected request {request.ReferenceNumber}. Note: {note}", null, ct);

        await _uow.SaveChangesAsync(ct);

        return await MapToDtoAsync(request, ct);
    }

    public async Task<DuplicateFlagDto> UpdateDuplicateFlagAsync(
        Guid flagId,
        UpdateDuplicateFlagDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        if (actorRole != UserRole.CaseManager && actorRole != UserRole.EmergencyCoordinator && actorRole != UserRole.SystemAdmin)
        {
            throw new AppException(403, "Only staff can review duplicate candidate flags.");
        }

        var candidate = await _duplicateRepo.GetByIdAsync(flagId, ct)
            ?? throw new AppException(404, "Duplicate candidate flag not found.");

        candidate.Status = dto.Status.Equals("merged", StringComparison.OrdinalIgnoreCase)
            ? DuplicateStatus.ConfirmedDuplicate
            : DuplicateStatus.Dismissed;

        candidate.ReviewedByUserId = actorId;
        candidate.ReviewedAtUtc = DateTime.UtcNow;

        await _duplicateRepo.UpdateAsync(candidate, ct);

        await _auditService.LogAsync(
            actorId, "ReviewDuplicateFlag", "DuplicateCandidate", candidate.Id.ToString(),
            $"Duplicate flag marked as {candidate.Status}", null, ct);

        await _uow.SaveChangesAsync(ct);

        return new DuplicateFlagDto(
            candidate.Id,
            candidate.RequestId,
            candidate.CandidateRequestId,
            candidate.SimilarityScore * 100m,
            new[] { "Description", "LocationProximity" },
            candidate.Status == DuplicateStatus.ConfirmedDuplicate ? "merged" : "kept_separate",
            candidate.ReviewedByUserId,
            candidate.ReviewedAtUtc);
    }

    public async Task SubmitFeedbackAsync(
        Guid id,
        FeedbackDto dto,
        Guid userId,
        CancellationToken ct = default)
    {
        var request = await _requestRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        if (request.RequesterUserId != userId)
        {
            throw new AppException(403, "Citizens can only submit feedback for their own requests.");
        }

        var existing = await _feedbackRepo.GetByRequestIdAsync(id, ct);
        if (existing != null)
        {
            throw new AppException(409, "Feedback has already been submitted for this request.");
        }

        var feedback = new AssistanceFeedback
        {
            RequestId = id,
            Rating = dto.Rating,
            Comment = dto.Comment,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _feedbackRepo.AddAsync(feedback, ct);
        await _auditService.LogAsync(
            userId, "SubmitFeedback", "AssistanceFeedback", feedback.Id.ToString(),
            $"Feedback submitted with rating {dto.Rating}", null, ct);

        await _uow.SaveChangesAsync(ct);
    }

    private async Task<AssistanceRequestDto> MapToDtoAsync(AssistanceRequest r, CancellationToken ct)
    {
        var requester = await _userRepo.GetByIdAsync(r.RequesterUserId, ct);
        string citizenName = requester?.FullName ?? "Citizen";

        var evidences = (await _evidenceRepo.GetByRequestIdAsync(r.Id, ct)) ?? new List<RequestEvidence>();
        var evidenceDtos = evidences.Select(e =>
        {
            string ext = Path.GetExtension(e.OriginalFileName).ToLowerInvariant();
            string type = (ext == ".jpg" || ext == ".jpeg" || ext == ".png") ? "image" : "document";
            return new EvidenceDto(
                e.Id,
                type,
                $"/api/requests/{r.Id}/evidence/{e.Id}",
                type == "image" ? $"/api/requests/{r.Id}/evidence/{e.Id}" : null,
                e.OriginalFileName,
                e.UploadedAtUtc);
        }).ToList();

        var histories = (await _historyRepo.GetByRequestIdAsync(r.Id, ct)) ?? new List<RequestHistory>();
        var historyDtos = new List<StatusHistoryEntryDto>();
        foreach (var h in histories.OrderBy(x => x.TimestampUtc))
        {
            string actorName = "System";
            if (h.ChangedByUserId.HasValue)
            {
                var actor = await _userRepo.GetByIdAsync(h.ChangedByUserId.Value, ct);
                actorName = actor?.FullName ?? "Staff";
            }
            historyDtos.Add(new StatusHistoryEntryDto(
                h.ToStatus.ToString().ToLowerInvariant(),
                h.TimestampUtc,
                h.ChangedByUserId ?? Guid.Empty,
                actorName,
                h.Note));
        }

        // Map AI Recommendation
        AiRecommendationDto? aiRecDto = null;
        var latestRec = await _aiRepo.GetLatestByRequestIdAsync(r.Id, ct);
        if (latestRec != null)
        {
            aiRecDto = AiTriageHelper.ToDto(latestRec);
        }

        // Compute AI triage lifecycle status ("analysing" | "ready" | "fallback" | "failed")
        string aiStatus;
        if (latestRec != null)
        {
            aiStatus = latestRec.IsFallbackRule ? "fallback" : "ready";
        }
        else
        {
            var outboxState = await _aiRepo.GetRequestOutboxAiStateAsync(r.Id, ct);
            if (!string.IsNullOrWhiteSpace(outboxState))
            {
                aiStatus = outboxState;
            }
            else
            {
                aiStatus = (DateTime.UtcNow - r.CreatedAtUtc) < TimeSpan.FromSeconds(45) ? "analysing" : "failed";
            }
        }

        // Map Human Decision
        HumanDecisionDto? humanDecisionDto = null;
        if (latestRec != null)
        {
            var decision = await _decisionRepo.GetByRecommendationIdAsync(latestRec.Id, ct);
            if (decision != null)
            {
                var decider = await _userRepo.GetByIdAsync(decision.DecidedByUserId, ct);
                decimal origScore = AiTriageHelper.ExtractUrgencyScore(latestRec);
                humanDecisionDto = new HumanDecisionDto(
                    decision.Id,
                    r.Id,
                    latestRec.Id,
                    decision.Decision.ToString().ToLowerInvariant(),
                    decision.DecidedByUserId,
                    decider?.FullName ?? "Case Officer",
                    decision.DecidedByRole,
                    latestRec.SuggestedValue.ToLowerInvariant(),
                    decision.FinalValue ?? latestRec.SuggestedValue.ToLowerInvariant(),
                    origScore,
                    r.PriorityScore ?? origScore,
                    decision.Reason,
                    decision.DecidedAtUtc);
            }
        }

        // Map Duplicate flags
        var duplicateEntities = (await _duplicateRepo.GetByRequestIdAsync(r.Id, ct)) ?? new List<DuplicateCandidate>();
        var duplicateFlags = duplicateEntities.Select(d => new DuplicateFlagDto(
            d.Id,
            d.RequestId,
            d.CandidateRequestId,
            d.SimilarityScore * 100m,
            new[] { "Description", "LocationProximity" },
            d.Status == DuplicateStatus.ConfirmedDuplicate ? "merged" : (d.Status == DuplicateStatus.Dismissed ? "kept_separate" : "pending"),
            d.ReviewedByUserId,
            d.ReviewedAtUtc)).ToList();

        string priorityString = r.Priority.ToString().ToLowerInvariant();
        if (r.PriorityScore.HasValue)
        {
            if (r.PriorityScore >= 80m) priorityString = "critical";
            else if (r.PriorityScore >= 60m) priorityString = "high";
            else if (r.PriorityScore >= 35m) priorityString = "medium";
            else priorityString = "low";
        }

        List<string>? specialNeeds = null;
        if (!string.IsNullOrWhiteSpace(r.SpecialNeedsJson))
        {
            try
            {
                specialNeeds = JsonSerializer.Deserialize<List<string>>(r.SpecialNeedsJson);
            }
            catch { }
        }

        return new AssistanceRequestDto(
            r.Id,
            r.ReferenceNumber,
            r.CrisisEventId,
            r.RequesterUserId,
            citizenName,
            r.HouseholdProfileId,
            r.Category.ToString().ToLowerInvariant(),
            priorityString,
            r.PriorityScore ?? 50m,
            r.Status.ToString().ToLowerInvariant(),
            r.Title ?? $"{r.Category} Support - {r.ReferenceNumber}",
            r.Description,
            new GeoLocation(r.Latitude ?? 6.9271m, r.Longitude ?? 79.8612m, r.AddressText, r.District ?? "Colombo", r.Province ?? "Western"),
            evidenceDtos,
            r.HouseholdSize ?? r.PeopleAffected,
            specialNeeds,
            aiRecDto,
            humanDecisionDto,
            duplicateFlags,
            historyDtos,
            r.AssignedCaseManagerId.HasValue ? r.AssignedCaseManagerId.ToString() : null,
            r.AssignedTeam,
            r.CreatedAtUtc,
            r.UpdatedAtUtc,
            r.ClosedAtUtc,
            r.DuplicateOfRequestId,
            r.IsFlaggedSuspicious,
            r.SuspiciousReason,
            aiStatus);
    }
}
