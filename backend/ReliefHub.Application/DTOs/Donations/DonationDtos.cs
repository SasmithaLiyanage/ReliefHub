using System.ComponentModel.DataAnnotations;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Donations;

/// <summary>Registered donor profile DTO.</summary>
public record DonorDto(
    Guid Id,
    Guid? UserId,
    Guid? OrganisationId,
    string DisplayName,
    string? Email,
    bool IsAnonymous,
    DateTime CreatedAtUtc);

/// <summary>Payload to register a new donor profile.</summary>
public record RegisterDonorRequest(
    [Required, MaxLength(200)] string DisplayName,
    [EmailAddress, MaxLength(200)] string? Email = null,
    Guid? OrganisationId = null,
    bool IsAnonymous = false);

/// <summary>Individual material item included in a material donation.</summary>
public record DonationItemDto(
    [Required, MaxLength(150)] string Name,
    [Range(0.01, 10000000)] decimal Quantity,
    [Required, MaxLength(40)] string Unit);

/// <summary>Donation representation aligned with frontend Donation type.</summary>
public record DonationDto(
    Guid Id,
    Guid DonorId,
    string DonorName,
    DonationType Type,
    decimal? Amount,
    string Currency,
    IReadOnlyList<DonationItemDto>? Items,
    Guid? CampaignId,
    string? CampaignName,
    DonationStatus Status,
    bool IsSuspicious,
    string? SuspiciousReason,
    bool IsFlagged,
    string? FlagReason,
    string? PaymentReference,
    DateTime CreatedAt,
    Guid CrisisEventId,
    decimal AllocatedAmount);

/// <summary>Payload to submit a monetary or material donation (Idempotency-Key header required).</summary>
public record CreateDonationRequest(
    [Required] DonationType Type,
    [Range(0.01, 1000000000)] decimal? Amount = null,
    [StringLength(3, MinimumLength = 3)] string Currency = "LKR",
    List<DonationItemDto>? Items = null,
    Guid? CampaignId = null,
    Guid? DonorId = null,
    [MaxLength(200)] string? DonorName = null,
    bool IsAnonymous = false,
    Guid? ResourceTypeId = null,
    [Range(0.01, 10000000)] decimal? Quantity = null,
    [MaxLength(1000)] string? MaterialDescription = null,
    [MaxLength(100)] string? PaymentMethodToken = null);

/// <summary>Payload to review/resolve a flagged suspicious donation.</summary>
public record ReviewDonationFlagRequest(
    bool IsFlagged,
    [MaxLength(1000)] string? Reason = null);

/// <summary>Approved allocation of donated funds to a crisis or resource allocation.</summary>
public record DonationAllocationDto(
    Guid Id,
    Guid DonationId,
    Guid CrisisEventId,
    Guid? ResourceAllocationId,
    decimal Amount,
    string Purpose,
    Guid ApprovedByUserId,
    DateTime AllocatedAtUtc,
    bool IsFlagged,
    string? FlagReason);

/// <summary>Payload to allocate a donation to a crisis event or resource allocation.</summary>
public record CreateDonationAllocationRequest(
    [Required] Guid CrisisEventId,
    [Range(0.01, 1000000000)] decimal Amount,
    [Required, MaxLength(1000)] string Purpose,
    Guid? ResourceAllocationId = null);

/// <summary>Recorded campaign expenditure.</summary>
public record ExpenditureDto(
    Guid Id,
    Guid CampaignId,
    decimal Amount,
    string Description,
    string Category,
    DateTime SpentAtUtc,
    Guid RecordedByUserId);

/// <summary>Payload to record an expenditure against a fundraising campaign.</summary>
public record CreateExpenditureRequest(
    [Range(0.01, 1000000000)] decimal Amount,
    [Required, MaxLength(2000)] string Description,
    [Required, MaxLength(100)] string Category,
    DateTime? SpentAtUtc = null);

/// <summary>Fundraising campaign DTO aligned with frontend DonationCampaign type.</summary>
public record DonationCampaignDto(
    Guid Id,
    string Name,
    string Description,
    decimal GoalAmount,
    decimal RaisedAmount,
    int DonorCount,
    DateTime StartDate,
    DateTime? EndDate,
    bool IsActive,
    CampaignStatus Status,
    string Currency,
    Guid CrisisEventId);

/// <summary>Payload to create a fundraising campaign.</summary>
public record CreateCampaignRequest(
    [Required, MaxLength(200)] string Name,
    [Required, MaxLength(2000)] string Description,
    [Required] Guid CrisisEventId,
    [Range(0, 10000000000)] decimal GoalAmount,
    [StringLength(3, MinimumLength = 3)] string Currency = "LKR",
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    CampaignStatus Status = CampaignStatus.Active);

/// <summary>Payload to update an existing fundraising campaign.</summary>
public record UpdateCampaignRequest(
    [Required, MaxLength(200)] string Name,
    [Required, MaxLength(2000)] string Description,
    [Range(0, 10000000000)] decimal GoalAmount,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    CampaignStatus Status = CampaignStatus.Active);

/// <summary>Public contribution summary omitting personal donor details when anonymous.</summary>
public record CampaignTransparencyContributionDto(
    Guid DonationId,
    string DonorDisplayName,
    DonationType Type,
    decimal? Amount,
    string Currency,
    DateTime ReceivedAtUtc);

/// <summary>Category breakdown of campaign spending.</summary>
public record CategorySpendDto(string Category, decimal Amount);

/// <summary>Public campaign transparency report showing totals raised, allocated, and spent.</summary>
public record CampaignTransparencyDto(
    Guid CampaignId,
    string CampaignName,
    string Description,
    Guid CrisisEventId,
    string Currency,
    decimal GoalAmount,
    decimal TotalRaised,
    decimal TotalAllocated,
    decimal TotalSpent,
    decimal RemainingBalance,
    decimal UtilizationRatePct,
    int DonorCount,
    int MonetaryDonationCount,
    int MaterialDonationCount,
    IReadOnlyList<CategorySpendDto> ExpendituresByCategory,
    IReadOnlyList<CampaignTransparencyContributionDto> RecentContributions);

/// <summary>Filter, sort, and pagination query for donations.</summary>
public record DonationFilterQuery(
    Guid? CrisisEventId = null,
    Guid? CampaignId = null,
    bool? Suspicious = null,
    DonationType? Type = null,
    DonationStatus? Status = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>Filter, sort, and pagination query for campaigns.</summary>
public record CampaignFilterQuery(
    Guid? CrisisEventId = null,
    CampaignStatus? Status = null,
    bool? ActiveOnly = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);
