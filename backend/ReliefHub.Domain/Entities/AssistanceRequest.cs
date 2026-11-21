using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Citizen request for assistance during a crisis.</summary>
public class AssistanceRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ReferenceNumber { get; set; } = "";
    public Guid RequesterUserId { get; set; }
    public Guid? HouseholdProfileId { get; set; }
    public Guid CrisisEventId { get; set; }
    public Guid? OperationalAreaId { get; set; }
    public RequestCategory Category { get; set; }
    public string Title { get; set; } = "";
    public Priority Priority { get; set; } = Priority.Low;
    public Priority DeclaredPriority { get; set; } = Priority.Low;
    public string Description { get; set; } = "";
    public string Language { get; set; } = "en";
    public string AddressText { get; set; } = "";
    public string? District { get; set; }
    public string? Province { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int PeopleAffected { get; set; }
    public int? HouseholdSize { get; set; }
    public string? SpecialNeedsJson { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Submitted;
    public decimal? PriorityScore { get; set; }
    public Guid? AssignedCaseManagerId { get; set; }
    public string? AssignedTeam { get; set; }
    public Guid? DuplicateOfRequestId { get; set; }
    public Guid? MergedIntoRequestId { get; set; }
    public bool IsFlaggedSuspicious { get; set; }
    public string? SuspiciousReason { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime? DueByUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
