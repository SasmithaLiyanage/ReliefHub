using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>
/// Manages the relief resource types catalogue (Phase 3.3).
/// Supports listing with filtering, pagination, sorting, retrieval by ID, and administrative CRUD.
/// </summary>
[ApiController]
[Route("api/resource-types")]
[Authorize]
public class ResourceTypesController : ControllerBase
{
    private readonly IResourceTypeService _resourceTypeService;

    public ResourceTypesController(IResourceTypeService resourceTypeService)
    {
        _resourceTypeService = resourceTypeService;
    }

    private Guid ActorId
    {
        get
        {
            var raw = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(raw, out var id) ? id : throw new AppException(401, "User ID claim is missing or invalid.");
        }
    }

    private UserRole ActorRole
    {
        get
        {
            var roleClaim = User.FindFirst("role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value;
            return Enum.TryParse<UserRole>(roleClaim, true, out var role) ? role : UserRole.Citizen;
        }
    }

    /// <summary>
    /// Returns a paginated, filtered, and sorted list of relief resource types.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(PagedResult<ResourceTypeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<ResourceTypeDto>>> List(
        [FromQuery] ResourceCategory? category,
        [FromQuery] bool? isPerishable,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDescending = false,
        CancellationToken ct = default)
    {
        var filters = new ResourceTypeFilterParams(category, isPerishable, search, page, pageSize, sortBy, sortDescending);
        var result = await _resourceTypeService.ListAsync(filters, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result);
    }

    /// <summary>
    /// Retrieves a single relief resource type by its unique identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(ResourceTypeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResourceTypeDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _resourceTypeService.GetByIdAsync(id, ct);
        return Ok(result);
    }

    /// <summary>
    /// Creates a new relief resource type (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(ResourceTypeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ResourceTypeDto>> Create(
        [FromBody] CreateResourceTypeRequest request,
        CancellationToken ct)
    {
        var created = await _resourceTypeService.CreateAsync(request, ActorId, ActorRole, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Updates an existing relief resource type by identifier (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(ResourceTypeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ResourceTypeDto>> Update(
        Guid id,
        [FromBody] UpdateResourceTypeRequest request,
        CancellationToken ct)
    {
        var updated = await _resourceTypeService.UpdateAsync(id, request, ActorId, ActorRole, ct);
        return Ok(updated);
    }

    /// <summary>
    /// Deletes an existing relief resource type if no inventory items reference it (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _resourceTypeService.DeleteAsync(id, ActorId, ActorRole, ct);
        return NoContent();
    }
}
