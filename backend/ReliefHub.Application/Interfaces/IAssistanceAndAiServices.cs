using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Requests;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

/// <summary>
/// Application service interface for managing humanitarian assistance requests.
/// </summary>
public interface IAssistanceRequestService
{
    Task<AssistanceRequestDto> CreateAsync(
        CreateAssistanceRequestDto dto,
        Guid requesterUserId,
        string? idempotencyKey,
        CancellationToken ct = default);

    Task<EvidenceDto> UploadEvidenceAsync(
        Guid requestId,
        Stream fileStream,
        string fileName,
        string contentType,
        long sizeBytes,
        Guid userId,
        UserRole role,
        CancellationToken ct = default);

    Task<(Stream Stream, string ContentType, string FileName)> DownloadEvidenceAsync(
        Guid requestId,
        Guid evidenceId,
        Guid userId,
        UserRole role,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> GetByIdAsync(
        Guid id,
        Guid userId,
        UserRole role,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> GetByReferenceNumberAsync(
        string refNumber,
        Guid userId,
        UserRole role,
        CancellationToken ct = default);

    Task<IReadOnlyList<AssistanceRequestDto>> GetMineAsync(
        Guid userId,
        CancellationToken ct = default);

    Task<PagedResult<AssistanceRequestDto>> ListAsync(
        RequestFilterParams filters,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> UpdateStatusAsync(
        Guid id,
        UpdateStatusDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> AssignAsync(
        Guid id,
        AssignRequestDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> EscalateAsync(
        Guid id,
        EscalateRequestDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> MergeAsync(
        Guid id,
        MergeRequestDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> CloseAsync(
        Guid id,
        string? note,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    Task<AssistanceRequestDto> RejectAsync(
        Guid id,
        string? note,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    Task<DuplicateFlagDto> UpdateDuplicateFlagAsync(
        Guid flagId,
        UpdateDuplicateFlagDto dto,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    Task SubmitFeedbackAsync(
        Guid id,
        FeedbackDto dto,
        Guid userId,
        CancellationToken ct = default);
}

/// <summary>
/// Application service interface for AI recommendation triage, HITL oversight, and governance.
/// </summary>
public interface IAiDecisionService
{
    Task<IReadOnlyList<AiRecommendationDto>> GetRecommendationsAsync(
        Guid? requestId,
        string? status,
        string? type,
        CancellationToken ct = default);

    Task<AiRecommendationDto> GetRecommendationByIdAsync(
        Guid id,
        CancellationToken ct = default);

    Task<HumanDecisionDto> MakeDecisionAsync(
        Guid recommendationId,
        DecisionRequestDto dto,
        Guid userId,
        string userName,
        UserRole userRole,
        CancellationToken ct = default);

    Task<PagedResult<AuditEventDto>> GetAiAuditsAsync(
        AiAuditFilterParams filters,
        CancellationToken ct = default);

    Task<AiStatsDto> GetAiStatsAsync(
        CancellationToken ct = default);

    Task<AiRecommendationDto> AnalyzeRequestRealtimeAsync(
        Guid requestId,
        CancellationToken ct = default);

    Task<AiHealthDto> GetHealthAsync(
        CancellationToken ct = default);
}
