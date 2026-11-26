using System.ComponentModel.DataAnnotations;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Logistics;

/// <summary>
/// Inter-agency partner coordination request matching the frontend PartnerRequest contract.
/// </summary>
public record PartnerRequestDto(
    Guid Id,
    Guid FromOrganisationId,
    string FromOrganisationName,
    Guid ToOrganisationId,
    string ToOrganisationName,
    PartnerRequestType Type,
    string Description,
    Guid? ResourceTypeId,
    string? ResourceTypeName,
    decimal? Quantity,
    PartnerRequestStatus Status,
    Guid CrisisEventId,
    string? CrisisEventName,
    Guid CreatedByUserId,
    string? CreatedByUserName,
    DateTime CreatedAt,
    DateTime? RespondedAt);

/// <summary>
/// Request payload to issue a new inter-agency request to a partner organization.
/// </summary>
public record CreatePartnerRequestInput
{
    [Required]
    public Guid ToOrganisationId { get; init; }

    /// <summary>
    /// Optional explicit requesting organisation ID (used when a coordinator is not
    /// bound to a single User.OrganisationId; validated against active organisations).
    /// </summary>
    public Guid? FromOrganisationId { get; init; }

    [Required]
    public PartnerRequestType Type { get; init; } = PartnerRequestType.ResourceRequest;

    [Required]
    [MaxLength(2000)]
    public string Description { get; init; } = string.Empty;

    public Guid? ResourceTypeId { get; init; }

    [Range(0.01, 10000000, ErrorMessage = "Requested quantity must be positive.")]
    public decimal? Quantity { get; init; }

    /// <summary>Optional measurement unit; when provided, validated against ResourceType.Unit.</summary>
    [MaxLength(20)]
    public string? Unit { get; init; }

    /// <summary>Optional AssistanceRequest link for shortage traceability.</summary>
    public Guid? AssistanceRequestId { get; init; }

    [Required]
    public Guid CrisisEventId { get; init; }
}

/// <summary>
/// Request payload to raise a partner resource request directly from an unresolved shortage.
/// </summary>
public record RaisePartnerRequestFromShortageInput
{
    [Required]
    public Guid AssistanceRequestId { get; init; }

    [Required]
    public Guid ResourceTypeId { get; init; }

    [Required]
    [Range(0.01, 10000000, ErrorMessage = "Shortage quantity must be positive.")]
    public decimal ShortageQuantity { get; init; }

    [Required]
    public Guid ToOrganisationId { get; init; }

    public Guid? FromOrganisationId { get; init; }

    public Guid? PrimaryAllocationId { get; init; }

    [MaxLength(20)]
    public string? Unit { get; init; }

    [MaxLength(1500)]
    public string? AdditionalNotes { get; init; }
}

/// <summary>
/// Request payload to accept or decline a partner assistance request.
/// </summary>
public record RespondPartnerRequestInput
{
    [Required]
    public PartnerRequestStatus Status { get; init; }

    [MaxLength(1000)]
    public string? ResponseNotes { get; init; }
}

/// <summary>
/// Filtering and pagination parameters for partner requests.
/// </summary>
public record PartnerRequestFilterParams(
    Guid? CrisisEventId = null,
    Guid? ToOrganisationId = null,
    Guid? FromOrganisationId = null,
    PartnerRequestType? Type = null,
    PartnerRequestStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50,
    string? SortBy = null,
    bool SortDescending = false);
