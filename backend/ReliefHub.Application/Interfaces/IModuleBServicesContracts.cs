using ReliefHub.Application.DTOs.Requests;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

/// <summary>
/// State Machine pattern: Enforces strictly allowed status transitions
/// and role-based permissions for assistance requests.
/// </summary>
public interface IRequestStateMachine
{
    void ValidateTransition(RequestStatus current, RequestStatus target, UserRole actorRole, bool isOwner);
    IReadOnlySet<RequestStatus> GetAllowedTransitions(RequestStatus current, UserRole actorRole, bool isOwner);
}

/// <summary>
/// Strategy pattern: Evaluates vulnerability weights and calculates a deterministic
/// priority score (0-100) and structured rationale.
/// </summary>
public interface IPriorityScoringStrategy
{
    PriorityScoreResult CalculateScore(PriorityScoringContext context);
}

public record PriorityScoringContext(
    Priority DeclaredPriority,
    int PeopleAffected,
    bool HasElderly,
    bool HasChildren,
    bool HasDisabledMember,
    RequestCategory Category,
    DateTime CreatedAtUtc);

public record PriorityScoreResult(
    decimal Score,
    string Rationale,
    Priority RecommendedPriority,
    string PriorityBracket);

/// <summary>
/// Multi-factor duplicate detection strategy using token similarity,
/// geo distance, category matching, and temporal proximity.
/// </summary>
public interface IDuplicateDetector
{
    Task<List<DuplicateDetectionResult>> DetectDuplicatesAsync(AssistanceRequest request, CancellationToken ct = default);
}

public record DuplicateDetectionResult(
    Guid CandidateRequestId,
    decimal SimilarityScore,
    IReadOnlyList<string> MatchedFields);

/// <summary>
/// AI provider contract for automated triage.
/// Implementations include external LLM with resilient retry and local rule-based fallback.
/// </summary>
public interface IAiProvider
{
    Task<AiTriageResult> AnalyzeRequestAsync(AiTriageInput input, CancellationToken ct = default);
}

public record AiTriageInput(
    string Category,
    string DeclaredUrgency,
    int PeopleAffected,
    string? District,
    string DescriptionCleaned,
    string? Title = null,
    int? HouseholdSize = null,
    bool HasElderly = false,
    bool HasChildren = false,
    bool HasDisabledMember = false,
    bool HasMedicalNeeds = false,
    bool IsPregnant = false,
    IReadOnlyList<string>? SpecialNeeds = null);

public record AiTriageResult(
    string RecommendedCategory,
    string RecommendedPriority,
    decimal PriorityScore,
    decimal Confidence,
    string Rationale,
    bool IsFallback,
    bool IsLikelySpam = false,
    IReadOnlyList<string>? MissingInformation = null,
    string? ModelName = null,
    string? ModelVersion = null,
    string? FallbackReason = null,
    string? RawOutputJson = null);

/// <summary>
/// File storage contract for request evidence files outside wwwroot.
/// </summary>
public interface IFileStorageService
{
    Task<SavedFileResult> SaveEvidenceAsync(Stream fileStream, string originalFileName, string contentType, long sizeBytes, CancellationToken ct = default);
    Task<(Stream Stream, string ContentType, string OriginalFileName)> GetEvidenceFileAsync(string storedFileName, string contentType, string originalFileName, CancellationToken ct = default);
}

public record SavedFileResult(string StoredFileName, string Sha256, long SizeBytes);
