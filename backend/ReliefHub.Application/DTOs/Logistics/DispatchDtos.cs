using System.ComponentModel.DataAnnotations;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Logistics;

/// <summary>
/// Dispatch and transit execution details for a resource allocation.
/// </summary>
public record DispatchRecordDto(
    Guid Id,
    Guid ResourceAllocationId,
    string VehicleDescription,
    string DriverName,
    string DriverPhone,
    DispatchStatus Status,
    DateTime? DispatchedAtUtc,
    DateTime? DeliveredAtUtc,
    decimal? RouteDistanceKm,
    int? EstimatedMinutes,
    string? Notes);

/// <summary>
/// Request payload to schedule and create a dispatch run.
/// </summary>
public record CreateDispatchRequest
{
    [Required]
    public Guid ResourceAllocationId { get; init; }

    [Required]
    [MaxLength(100)]
    public string VehicleDescription { get; init; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string DriverName { get; init; } = string.Empty;

    [Required]
    [MaxLength(30)]
    [Phone]
    public string DriverPhone { get; init; } = string.Empty;

    [Range(0, 10000, ErrorMessage = "Route distance must be non-negative.")]
    public decimal? RouteDistanceKm { get; init; }

    [Range(0, 100000, ErrorMessage = "Estimated minutes must be non-negative.")]
    public int? EstimatedMinutes { get; init; }

    [MaxLength(1000)]
    public string? Notes { get; init; }
}

/// <summary>
/// Request payload to update dispatch transit progress.
/// </summary>
public record UpdateDispatchStatusRequest
{
    [Required]
    public DispatchStatus Status { get; init; }

    [MaxLength(1000)]
    public string? Notes { get; init; }

    /// <summary>
    /// Optional timestamp for historical tracking; defaults to UTC now.
    /// </summary>
    public DateTime? TimestampUtc { get; init; }
}

/// <summary>
/// Filtering and pagination parameters for dispatch queries.
/// </summary>
public record DispatchFilterParams(
    Guid? ResourceAllocationId = null,
    DispatchStatus? Status = null,
    string? DriverSearch = null,
    int Page = 1,
    int PageSize = 50,
    string? SortBy = null,
    bool SortDescending = false);
