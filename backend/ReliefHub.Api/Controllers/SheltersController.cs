using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Shelters;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Emergency shelter management, concurrency-safe bed allocation, check-in/out, and matching.</summary>
[ApiController]
[Route("api/shelters")]
public class SheltersController : ControllerBase
{
    private readonly IShelterService _shelters;

    public SheltersController(IShelterService shelters) => _shelters = shelters;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();
    private bool IsAuthenticated => User.Identity?.IsAuthenticated == true;

    /// <summary>Lists shelters with optional filtering, sorting, and pagination. Public callers see only Open/Full shelters without private contact details.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ShelterDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ShelterDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] string? district,
        [FromQuery] ShelterStatus? status,
        [FromQuery] bool? isAccessible,
        [FromQuery] FacilityType? facility,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        [FromQuery] bool includeAllStatuses = false,
        CancellationToken ct = default)
    {
        var result = await _shelters.ListAsync(
            new ShelterFilterQuery(crisisEventId, district, status, isAccessible, facility, search, sortBy, sortDir, page, pageSize, includeAllStatuses),
            IsAuthenticated,
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Retrieves a single shelter by ID.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ShelterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShelterDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _shelters.GetByIdAsync(id, IsAuthenticated, ct));

    /// <summary>Creates a new emergency shelter (ShelterAdmin or EmergencyCoordinator).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(ShelterDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShelterDto>> Create([FromBody] CreateShelterRequest req, CancellationToken ct)
    {
        var created = await _shelters.CreateAsync(ActorId, req, Ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Updates an existing emergency shelter.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(ShelterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ShelterDto>> Update(Guid id, [FromBody] UpdateShelterRequest req, CancellationToken ct)
        => Ok(await _shelters.UpdateAsync(ActorId, id, req, Ip, ct));

    /// <summary>Closes or deletes a shelter that has no active allocations.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _shelters.DeleteAsync(ActorId, id, Ip, ct);
        return NoContent();
    }

    /// <summary>Lists facilities available at a shelter.</summary>
    [HttpGet("{id:guid}/facilities")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ShelterFacilityDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ShelterFacilityDto>>> ListFacilities(Guid id, CancellationToken ct)
        => Ok(await _shelters.ListFacilitiesAsync(id, ct));

    /// <summary>Adds or updates a facility on a shelter.</summary>
    [HttpPost("{id:guid}/facilities")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(ShelterFacilityDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShelterFacilityDto>> UpsertFacility(Guid id, [FromBody] UpsertShelterFacilityRequest req, CancellationToken ct)
        => Ok(await _shelters.UpsertFacilityAsync(ActorId, id, req, Ip, ct));

    /// <summary>Removes a facility from a shelter.</summary>
    [HttpDelete("{id:guid}/facilities/{facilityId:guid}")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteFacility(Guid id, Guid facilityId, CancellationToken ct)
    {
        await _shelters.DeleteFacilityAsync(ActorId, id, facilityId, Ip, ct);
        return NoContent();
    }

    /// <summary>Lists allocations for a shelter (staff only).</summary>
    [HttpGet("{id:guid}/allocations")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(IReadOnlyList<ShelterAllocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ShelterAllocationDto>>> ListAllocations(Guid id, CancellationToken ct)
        => Ok(await _shelters.ListAllocationsAsync(ActorId, id, ct));

    /// <summary>Allocates beds in a shelter using concurrency-safe RowVersion and transactional check constraints.</summary>
    [HttpPost("{id:guid}/allocations")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(ShelterAllocationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ShelterAllocationDto>> Allocate(Guid id, [FromBody] AllocateShelterRequest req, CancellationToken ct)
    {
        var created = await _shelters.AllocateAsync(ActorId, id, req, Ip, ct);
        return CreatedAtAction(nameof(ListAllocations), new { id }, created);
    }

    /// <summary>Checks in a displaced family or existing allocation, updating occupancy, status, and outbox events.</summary>
    [HttpPost("{id:guid}/check-in")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(ShelterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ShelterDto>> CheckIn(Guid id, [FromBody] CheckInShelterRequest req, CancellationToken ct)
        => Ok(await _shelters.CheckInAsync(ActorId, id, req, Ip, ct));

    /// <summary>Checks out an allocation from a shelter, freeing capacity and updating status.</summary>
    [HttpPost("{id:guid}/check-out")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(ShelterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShelterDto>> CheckOut(Guid id, [FromBody] CheckOutShelterRequest req, CancellationToken ct)
        => Ok(await _shelters.CheckOutAsync(ActorId, id, req, Ip, ct));

    /// <summary>Ranks candidate shelters via IShelterMatchingStrategy and creates a pending AiRecommendation for human approval.</summary>
    [HttpGet("recommend")]
    [Authorize(Policy = Policies.RecommendShelters)]
    [ProducesResponseType(typeof(ShelterRecommendationResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShelterRecommendationResponseDto>> Recommend([FromQuery] Guid requestId, CancellationToken ct)
        => Ok(await _shelters.RecommendAsync(ActorId, requestId, Ip, ct));

    /// <summary>Requests extra resources or partner support when shelter capacity or supplies are insufficient.</summary>
    [HttpPost("{id:guid}/resource-requests")]
    [Authorize(Policy = Policies.ManageShelters)]
    [ProducesResponseType(typeof(ShelterResourceRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ShelterResourceRequestDto>> RequestExtraResources(
        Guid id,
        [FromBody] RequestExtraShelterResourcesRequest req,
        CancellationToken ct)
    {
        var created = await _shelters.RequestExtraResourcesAsync(ActorId, id, req, Ip, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
