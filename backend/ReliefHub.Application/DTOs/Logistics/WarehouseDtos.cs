using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.Common;

namespace ReliefHub.Application.DTOs.Logistics;

/// <summary>
/// Operational depot representation matching the frontend ResourceDepot contract.
/// </summary>
public record ResourceDepotDto(
    Guid Id,
    string Name,
    GeoLocation Location,
    Guid? CrisisEventId,
    int TotalItems);

/// <summary>
/// Detailed warehouse representation including administrative and contact details.
/// </summary>
public record WarehouseDto(
    Guid Id,
    string Name,
    Guid OrganisationId,
    string? OrganisationName,
    Guid? CrisisEventId,
    string AddressText,
    string? District,
    string? Province,
    decimal Latitude,
    decimal Longitude,
    GeoLocation Location,
    bool IsActive,
    int TotalItems,
    decimal TotalStockQuantity);

/// <summary>
/// Request payload to create a new relief warehouse or depot.
/// </summary>
public record CreateWarehouseRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    [Required]
    public Guid OrganisationId { get; init; }

    public Guid? CrisisEventId { get; init; }

    [Required]
    [MaxLength(500)]
    public string AddressText { get; init; } = string.Empty;

    [MaxLength(100)]
    public string? District { get; init; }

    [MaxLength(100)]
    public string? Province { get; init; }

    [Range(-90, 90)]
    public decimal Latitude { get; init; }

    [Range(-180, 180)]
    public decimal Longitude { get; init; }

    public bool IsActive { get; init; } = true;
}

/// <summary>
/// Request payload to update an existing warehouse or depot.
/// </summary>
public record UpdateWarehouseRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    public Guid? CrisisEventId { get; init; }

    [Required]
    [MaxLength(500)]
    public string AddressText { get; init; } = string.Empty;

    [MaxLength(100)]
    public string? District { get; init; }

    [MaxLength(100)]
    public string? Province { get; init; }

    [Range(-90, 90)]
    public decimal Latitude { get; init; }

    [Range(-180, 180)]
    public decimal Longitude { get; init; }

    public bool IsActive { get; init; } = true;
}

/// <summary>
/// Filtering and pagination parameters for querying warehouses and depots.
/// </summary>
public record WarehouseFilterParams(
    Guid? CrisisEventId = null,
    Guid? OrganisationId = null,
    string? District = null,
    string? Province = null,
    string? Search = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 50,
    string? SortBy = null,
    bool SortDescending = false);
