using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Api.Controllers;

/// <summary>
/// Operational endpoint for relief depots (Phase 3.3 / API Contract compatibility).
/// Exposes active depots, geo-locations, and real-time inventory counts for field coordination and maps.
/// </summary>
[ApiController]
[Route("api/depots")]
[Authorize]
public class DepotsController : ControllerBase
{
    private readonly IWarehouseService _warehouseService;

    public DepotsController(IWarehouseService warehouseService)
    {
        _warehouseService = warehouseService;
    }

    /// <summary>
    /// Returns active resource depots and their current stock levels, optionally filtered by crisis event and paginated.
    /// Emits <c>X-Total-Count</c> and returns a plain JSON array matching <c>docs/api-contract.md</c>.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(IReadOnlyList<ResourceDepotDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ResourceDepotDto>>> GetActiveDepots(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var depots = await _warehouseService.GetActiveDepotsAsync(crisisEventId, ct);
        var (normPage, normSize) = PaginationHelper.Normalize(page, pageSize);
        Response.Headers["X-Total-Count"] = depots.Count.ToString();

        var paged = depots
            .Skip((normPage - 1) * normSize)
            .Take(normSize)
            .ToList()
            .AsReadOnly();

        return Ok(paged);
    }

    /// <summary>
    /// Retrieves a single depot facility by identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(WarehouseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WarehouseDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _warehouseService.GetByIdAsync(id, ct);
        return Ok(result);
    }
}
