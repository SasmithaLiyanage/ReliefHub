using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Shelters;

/// <summary>Public and operational shelter representation aligned with frontend Shelter interface.</summary>
public record ShelterDto(
    Guid Id,
    string Name,
    GeoLocationDto Location,
    int TotalCapacity,
    int CurrentOccupancy,
    int AvailableCapacity,
    ShelterStatus Status,
    IReadOnlyList<string> Facilities,
    IReadOnlyList<string> AccessibilityFeatures,
    IReadOnlyList<string> Services,
    string ContactPerson,
    string ContactPhone,
    bool IsActive,
    Guid? CrisisEventId,
    Guid OrganisationId,
    Guid? OperationalAreaId,
    bool IsAccessible);

/// <summary>Facility input when creating or updating a shelter.</summary>
public record ShelterFacilityInput(
    [Required] FacilityType Type,
    bool IsAvailable = true,
    [MaxLength(1000)] string? Notes = null);

/// <summary>Payload to create a new shelter.</summary>
public record CreateShelterRequest(
    [Required, MaxLength(200)] string Name,
    [Required] Guid OrganisationId,
    Guid? CrisisEventId,
    Guid? OperationalAreaId,
    [Required, MaxLength(500)] string AddressText,
    [Range(-90, 90)] decimal Latitude,
    [Range(-180, 180)] decimal Longitude,
    [Range(0, 100000)] int Capacity,
    bool IsAccessible = false,
    ShelterStatus Status = ShelterStatus.Open,
    [MaxLength(40)] string? ContactPhone = null,
    [MaxLength(120)] string? ContactPerson = null,
    [MaxLength(100)] string? District = null,
    [MaxLength(100)] string? Province = null,
    Guid? ManagerUserId = null,
    List<ShelterFacilityInput>? Facilities = null);

/// <summary>Payload to update an existing shelter.</summary>
public record UpdateShelterRequest(
    [Required, MaxLength(200)] string Name,
    Guid? CrisisEventId,
    Guid? OperationalAreaId,
    [Required, MaxLength(500)] string AddressText,
    [Range(-90, 90)] decimal Latitude,
    [Range(-180, 180)] decimal Longitude,
    [Range(0, 100000)] int Capacity,
    bool IsAccessible,
    ShelterStatus Status,
    [MaxLength(40)] string? ContactPhone = null,
    [MaxLength(120)] string? ContactPerson = null,
    [MaxLength(100)] string? District = null,
    [MaxLength(100)] string? Province = null,
    Guid? ManagerUserId = null);

/// <summary>Filtering, sorting, and pagination options for shelter queries.</summary>
public record ShelterFilterQuery(
    Guid? CrisisEventId = null,
    string? District = null,
    ShelterStatus? Status = null,
    bool? IsAccessible = null,
    FacilityType? Facility = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100,
    bool IncludeAllStatuses = false);

/// <summary>Individual shelter facility DTO.</summary>
public record ShelterFacilityDto(
    Guid Id,
    Guid ShelterId,
    FacilityType Type,
    bool IsAvailable,
    string? Notes);

/// <summary>Payload to add or update a shelter facility.</summary>
public record UpsertShelterFacilityRequest(
    [Required] FacilityType Type,
    bool IsAvailable = true,
    [MaxLength(1000)] string? Notes = null);

/// <summary>Household allocation record for a shelter.</summary>
public record ShelterAllocationDto(
    Guid Id,
    Guid ShelterId,
    string ShelterName,
    Guid HouseholdProfileId,
    string HeadOfHousehold,
    Guid? RequestId,
    int PeopleCount,
    ShelterAllocationStatus Status,
    Guid? AiRecommendationId,
    Guid AllocatedByUserId,
    DateTime AllocatedAtUtc,
    DateTime? CheckedInAtUtc,
    DateTime? CheckedOutAtUtc);

/// <summary>Request to allocate shelter beds to a household (prevents over-allocation).</summary>
public record AllocateShelterRequest(
    Guid? HouseholdProfileId = null,
    [MaxLength(120)] string? HeadOfHousehold = null,
    Guid? RequestId = null,
    [Range(1, 100)] int PeopleCount = 1,
    List<string>? SpecialNeeds = null,
    Guid? AiRecommendationId = null,
    bool CheckInImmediately = false);

/// <summary>Request to check in a family or existing allocation at a shelter.</summary>
public record CheckInShelterRequest(
    Guid? AllocationId = null,
    Guid? HouseholdProfileId = null,
    [MaxLength(120)] string? HeadOfHousehold = null,
    [Range(1, 100)] int PeopleCount = 1,
    List<string>? SpecialNeeds = null,
    Guid? RequestId = null);

/// <summary>Request to check out an existing allocation from a shelter.</summary>
public record CheckOutShelterRequest([Required] Guid AllocationId);

/// <summary>Numeric constraint entry matching frontend ConstraintBreakdown.</summary>
public record NumericConstraintDto(decimal Value, bool Met, string Label);

/// <summary>Boolean constraint entry matching frontend ConstraintBreakdown.</summary>
public record BoolConstraintDto(bool Value, bool Met, string Label);

/// <summary>Constraint breakdown returned inside shelter and volunteer recommendations.</summary>
public record ConstraintBreakdownDto(
    NumericConstraintDto Distance,
    NumericConstraintDto? Stock = null,
    BoolConstraintDto? Accessibility = null,
    NumericConstraintDto? Capacity = null);

/// <summary>Ranked shelter suitability match produced by IShelterMatchingStrategy.</summary>
public record ShelterMatchDto(
    Guid ShelterId,
    string ShelterName,
    decimal Distance,
    decimal SuitabilityScore,
    int AvailableCapacity,
    ConstraintBreakdownDto Constraints);

/// <summary>Shelter recommendation response including AiRecommendation requiring human approval.</summary>
public record ShelterRecommendationResponseDto(
    Guid RecommendationId,
    RecommendationStatus Status,
    Guid RequestId,
    IReadOnlyList<ShelterMatchDto> Matches);

/// <summary>Request extra supplies or partner support when shelter capacity/resources are insufficient.</summary>
public record RequestExtraShelterResourcesRequest(
    Guid? PartnerOrganisationId,
    Guid? ResourceTypeId,
    [Range(0.01, 1000000)] decimal? Quantity,
    [Required, MaxLength(2000)] string Description,
    PartnerRequestType Type = PartnerRequestType.ResourceRequest,
    Guid? CrisisEventId = null);

/// <summary>Created partner/resource request linked to a shelter shortfall.</summary>
public record ShelterResourceRequestDto(
    Guid Id,
    Guid ShelterId,
    Guid RequestingOrganisationId,
    Guid PartnerOrganisationId,
    PartnerRequestType Type,
    string Description,
    Guid? ResourceTypeId,
    decimal? Quantity,
    PartnerRequestStatus Status,
    Guid CrisisEventId,
    DateTime CreatedAtUtc);
