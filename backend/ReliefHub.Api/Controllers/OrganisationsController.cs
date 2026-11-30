using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Admin;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Partner and relief organisations CRUD.</summary>
[ApiController]
[Route("api/organisations")]
public class OrganisationsController : ControllerBase
{
    private readonly IAdminService _admin;

    public OrganisationsController(IAdminService admin) => _admin = admin;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists organisations with filtering, sorting, and pagination (staff).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(IReadOnlyList<OrganisationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<OrganisationDto>>> List(
        [FromQuery] OrganisationType? type,
        [FromQuery] bool? isActive,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _admin.ListOrganisationsAsync(
            new OrganisationFilterQuery(type, isActive, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Gets a single organisation by ID (staff).</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(OrganisationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrganisationDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _admin.GetOrganisationByIdAsync(id, ct));

    /// <summary>Creates a participating organisation.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManagePartners)]
    [ProducesResponseType(typeof(OrganisationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OrganisationDto>> Create([FromBody] CreateOrganisationRequest req, CancellationToken ct)
    {
        var created = await _admin.CreateOrganisationAsync(ActorId, req, Ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Updates an existing organisation.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManagePartners)]
    [ProducesResponseType(typeof(OrganisationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrganisationDto>> Update(Guid id, [FromBody] UpdateOrganisationRequest req, CancellationToken ct)
        => Ok(await _admin.UpdateOrganisationAsync(ActorId, id, req, Ip, ct));

    /// <summary>Deletes an organisation that has no linked users, shelters, or partner requests.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManagePartners)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _admin.DeleteOrganisationAsync(ActorId, id, Ip, ct);
        return NoContent();
    }
}
