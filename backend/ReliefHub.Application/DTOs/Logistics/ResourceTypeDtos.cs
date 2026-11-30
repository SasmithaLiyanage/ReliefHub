using System.ComponentModel.DataAnnotations;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Logistics;

/// <summary>
/// Data transfer object representing a relief resource type and unit.
/// </summary>
public record ResourceTypeDto(
    Guid Id,
    string Name,
    ResourceCategory Category,
    string Unit,
    bool IsPerishable);

/// <summary>
/// Request payload to create a new resource type.
/// </summary>
public record CreateResourceTypeRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required]
    public ResourceCategory Category { get; init; } = ResourceCategory.Other;

    [Required]
    [MaxLength(20)]
    public string Unit { get; init; } = string.Empty;

    public bool IsPerishable { get; init; }
}

/// <summary>
/// Request payload to update an existing resource type.
/// </summary>
public record UpdateResourceTypeRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required]
    public ResourceCategory Category { get; init; } = ResourceCategory.Other;

    [Required]
    [MaxLength(20)]
    public string Unit { get; init; } = string.Empty;

    public bool IsPerishable { get; init; }
}

/// <summary>
/// Filtering, sorting, and pagination parameters for resource type queries.
/// </summary>
public record ResourceTypeFilterParams(
    ResourceCategory? Category = null,
    bool? IsPerishable = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50,
    string? SortBy = null,
    bool SortDescending = false);
