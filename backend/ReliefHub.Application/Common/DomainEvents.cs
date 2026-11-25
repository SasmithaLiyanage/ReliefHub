namespace ReliefHub.Application.Common;

/// <summary>
/// Domain events emitted during Module B operations.
/// </summary>
public static class EventTypes
{
    public const string RequestSubmitted = "RequestSubmitted";
    public const string RequestStatusChanged = "RequestStatusChanged";
    public const string AiRecommendationCreated = "AiRecommendationCreated";
    public const string AiDecisionMade = "AiDecisionMade";
}

public record RequestSubmittedEvent(
    Guid RequestId,
    string ReferenceNumber,
    Guid CrisisEventId,
    Guid RequesterUserId,
    string Category,
    string DeclaredUrgency,
    decimal? Latitude,
    decimal? Longitude,
    string Description,
    int PeopleAffected,
    Guid? HouseholdProfileId);

public record RequestStatusChangedEvent(
    Guid RequestId,
    string? FromStatus,
    string ToStatus,
    Guid? ChangedByUserId,
    string? Note);

public record AiRecommendationCreatedEvent(
    Guid RecommendationId,
    Guid RequestId,
    string RecommendedPriority,
    decimal ConfidenceScore,
    bool IsFallbackRule);

public record AiDecisionMadeEvent(
    Guid RequestId,
    Guid RecommendationId,
    string Action,
    Guid DecidedByUserId,
    string DecidedByRole,
    DateTime TimestampUtc);
