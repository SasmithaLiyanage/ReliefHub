using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Donations;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Humanitarian fundraising campaigns CRUD and expenditure recording.</summary>
[ApiController]
[Route("api/campaigns")]
public class CampaignsController : ControllerBase
{
    private readonly IDonationService _donations;

    public CampaignsController(IDonationService donations) => _donations = donations;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists fundraising campaigns with computed raised totals and donor counts.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(IReadOnlyList<DonationCampaignDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<DonationCampaignDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] CampaignStatus? status,
        [FromQuery] bool? activeOnly,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _donations.ListCampaignsAsync(
            new CampaignFilterQuery(crisisEventId, status, activeOnly, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Retrieves a single fundraising campaign by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(DonationCampaignDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DonationCampaignDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _donations.GetCampaignByIdAsync(id, ct));

    /// <summary>Creates a new fundraising campaign (DonorOfficer).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageDonations)]
    [ProducesResponseType(typeof(DonationCampaignDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DonationCampaignDto>> Create([FromBody] CreateCampaignRequest req, CancellationToken ct)
    {
        var created = await _donations.CreateCampaignAsync(ActorId, req, Ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Updates an existing fundraising campaign (DonorOfficer).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageDonations)]
    [ProducesResponseType(typeof(DonationCampaignDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DonationCampaignDto>> Update(Guid id, [FromBody] UpdateCampaignRequest req, CancellationToken ct)
        => Ok(await _donations.UpdateCampaignAsync(ActorId, id, req, Ip, ct));

    /// <summary>Deletes a fundraising campaign that has no donations (DonorOfficer).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageDonations)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _donations.DeleteCampaignAsync(ActorId, id, Ip, ct);
        return NoContent();
    }

    /// <summary>Lists recorded expenditures for a campaign.</summary>
    [HttpGet("{id:guid}/expenditures")]
    [Authorize(Policy = Policies.ViewDonations)]
    [ProducesResponseType(typeof(IReadOnlyList<ExpenditureDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExpenditureDto>>> ListExpenditures(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _donations.ListExpendituresAsync(id, page, pageSize, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Records an expenditure against a fundraising campaign (DonorOfficer).</summary>
    [HttpPost("{id:guid}/expenditures")]
    [Authorize(Policy = Policies.ManageDonations)]
    [ProducesResponseType(typeof(ExpenditureDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ExpenditureDto>> RecordExpenditure(Guid id, [FromBody] CreateExpenditureRequest req, CancellationToken ct)
    {
        var created = await _donations.RecordExpenditureAsync(ActorId, id, req, Ip, ct);
        return CreatedAtAction(nameof(ListExpenditures), new { id }, created);
    }
}
