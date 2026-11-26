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
/// Manages warehouse inventory items, quantities, and stock adjustments (Phase 3.4).
/// Provides endpoints under both api/inventory and api/logistics/inventory.
/// </summary>
[ApiController]
[Route("api/inventory")]
[Route("api/logistics/inventory")]
[Authorize]
public class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventoryService;

    public InventoryController(IInventoryService inventoryService)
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
    /// Returns a paginated, filtered list of warehouse inventory items.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(PagedResult<InventoryItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<InventoryItemDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? resourceTypeId,
        [FromQuery] string? category,
        [FromQuery] string? type,
        [FromQuery] bool? lowStock,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDescending = false,
        CancellationToken ct = default)
    {
        var filters = new InventoryFilterParams(crisisEventId, warehouseId, resourceTypeId, category, type, lowStock, search, page, pageSize, sortBy, sortDescending);
        var result = await _inventoryService.ListAsync(filters, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result);
    }

    /// <summary>
    /// Retrieves a single inventory item by identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(InventoryItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InventoryItemDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _inventoryService.GetByIdAsync(id, ct);
        return Ok(result);
    }

    /// <summary>
    /// Creates a new warehouse inventory record (ResourceManager or EmergencyCoordinator).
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
    /// Updates reorder threshold or metadata for an inventory item (ResourceManager or EmergencyCoordinator).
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
    /// Adjusts inventory stock quantity (Receive, Dispatch, Loss, Correction) under concurrency control.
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

    /// <summary>
    /// Deletes an inventory record if zero stock, zero reservations, and no dependent allocations exist.
    /// Optionally verifies a Base64-encoded <paramref name="rowVersion"/> query parameter or <c>If-Match</c> header;
    /// EF Core also enforces database-level row-version checks inside the transaction.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] string? rowVersion = null,
        [FromHeader(Name = "If-Match")] string? ifMatch = null,
        CancellationToken ct = default)
    {
        byte[]? expectedRowVersion = null;
        string? rawToken = !string.IsNullOrWhiteSpace(rowVersion) ? rowVersion : ifMatch;
        if (!string.IsNullOrWhiteSpace(rawToken))
        {
            string trimmed = rawToken.Trim().Trim('"');
            try
            {
                expectedRowVersion = Convert.FromBase64String(trimmed);
            }
            catch (FormatException)
            {
                throw new AppException(422, "Invalid Base64 RowVersion / If-Match concurrency token.");
            }
        }

        await _inventoryService.DeleteAsync(id, ActorId, ActorRole, expectedRowVersion, ct);
        return NoContent();
    }

    /// <summary>
    /// Retrieves all inventory items currently below their designated reorder threshold.
    /// </summary>
    [HttpGet("low-stock")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(IReadOnlyList<InventoryItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<InventoryItemDto>>> GetLowStock(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? crisisEventId,
        CancellationToken ct)
    {
        var result = await _inventoryService.GetLowStockItemsAsync(warehouseId, crisisEventId, ct);
        return Ok(result);
    }

    /// <summary>
    /// Retrieves available inventory items for a specific resource type across active warehouses.
    /// </summary>
    [HttpGet("available")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(IReadOnlyList<InventoryItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<InventoryItemDto>>> GetAvailable(
        [FromQuery] Guid resourceTypeId,
        [FromQuery] Guid? crisisEventId,
        CancellationToken ct)
    {
        var result = await _inventoryService.GetAvailableByResourceTypeAsync(resourceTypeId, crisisEventId, ct);
        return Ok(result);
    }
}
