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
/// Frontend-facing resources endpoint matching api/resources contract (docs/api-contract.md).
/// Provides flattened resource representations with depot and stock information.
/// </summary>
[ApiController]
[Route("api/resources")]
[Authorize]
public class ResourcesController : ControllerBase
{
    private readonly IInventoryService _inventoryService;

    public ResourcesController(IInventoryService inventoryService)
    {
        _inventoryService = inventoryService;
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
    /// Returns a list of resources with depot names, stock quantities, and categories.
    /// Supports <c>?crisisEventId</c>, <c>?type</c>/<c>?category</c>, <c>?lowStock</c>, <c>?warehouseId</c>, <c>?search</c>, sorting, and pagination.
    /// Emits <c>X-Total-Count</c> and returns a plain JSON array matching <c>docs/api-contract.md</c>.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(IReadOnlyList<ResourceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ResourceDto>>> List(
        [FromQuery] Guid? crisisEventId = null,
        [FromQuery] string? type = null,
        [FromQuery] ResourceCategory? category = null,
        [FromQuery] bool? lowStock = null,
        [FromQuery] Guid? warehouseId = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDescending = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var filters = new InventoryFilterParams(
            CrisisEventId:  crisisEventId,
            WarehouseId:    warehouseId,
            ResourceTypeId: null,
            Category:       category?.ToString(),
            Type:           type,
            LowStock:       lowStock,
            Search:         search,
            Page:           page,
            PageSize:       pageSize,
            SortBy:         sortBy,
            SortDescending: sortDescending);
        var result = await _inventoryService.ListResourcesAsync(filters, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>
    /// Retrieves a single resource item by its inventory identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(ResourceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResourceDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _inventoryService.GetResourceByIdAsync(id, ct);
        return Ok(result);
    }

    /// <summary>
    /// Creates a new inventory resource record (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(InventoryItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<InventoryItemDto>> Create(
        [FromBody] CreateInventoryItemRequest request,
        CancellationToken ct)
    {
        var created = await _inventoryService.CreateAsync(request, ActorId, ActorRole, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Updates reorder threshold or metadata for a resource (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(InventoryItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<InventoryItemDto>> Update(
        Guid id,
        [FromBody] UpdateInventoryItemRequest request,
        CancellationToken ct)
    {
        var updated = await _inventoryService.UpdateAsync(id, request, ActorId, ActorRole, ct);
        return Ok(updated);
    }

    /// <summary>
    /// Adjusts stock for a resource record (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpPost("{id:guid}/adjust")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(InventoryItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<InventoryItemDto>> AdjustStock(
        Guid id,
        [FromBody] StockAdjustmentRequest request,
        CancellationToken ct)
    {
        var result = await _inventoryService.AdjustStockAsync(id, request, ActorId, ActorRole, ct);
        return Ok(result);
    }
}
