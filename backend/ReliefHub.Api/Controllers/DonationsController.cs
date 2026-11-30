using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Donations;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Donation intake, flagging review, crisis/resource fund allocations, expenditures, and public campaign transparency.</summary>
[ApiController]
[Route("api/donations")]
public class DonationsController : ControllerBase
{
    private readonly IDonationService _donations;

    public DonationsController(IDonationService donations) => _donations = donations;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists monetary and material donations with filtering, sorting, and pagination.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ViewDonations)]
    [ProducesResponseType(typeof(IReadOnlyList<DonationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<DonationDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] Guid? campaignId,
        [FromQuery] bool? suspicious,
        [FromQuery] DonationType? type,
        [FromQuery] DonationStatus? status,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _donations.ListDonationsAsync(
            new DonationFilterQuery(crisisEventId, campaignId, suspicious, type, status, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Retrieves a single donation by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.ViewDonations)]
    [ProducesResponseType(typeof(DonationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DonationDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _donations.GetDonationByIdAsync(id, ct));

    /// <summary>Creates a monetary or material donation. Requires an Idempotency-Key header.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(DonationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DonationDto>> Create(
        [FromBody] CreateDonationRequest req,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var created = await _donations.CreateDonationAsync(ActorId, req, idempotencyKey, Ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Reviews and updates the suspicious flag on a donation (DonorOfficer).</summary>
    [HttpPut("{id:guid}/review")]
    [Authorize(Policy = Policies.ManageDonations)]
    [ProducesResponseType(typeof(DonationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DonationDto>> ReviewFlag(Guid id, [FromBody] ReviewDonationFlagRequest req, CancellationToken ct)
        => Ok(await _donations.ReviewFlagAsync(ActorId, id, req, Ip, ct));

    /// <summary>Lists donation fund allocations across crises.</summary>
    [HttpGet("allocations")]
    [Authorize(Policy = Policies.ViewDonations)]
    [ProducesResponseType(typeof(IReadOnlyList<DonationAllocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<DonationAllocationDto>>> ListAllocations(
        [FromQuery] Guid? donationId,
        [FromQuery] Guid? crisisEventId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _donations.ListAllocationsAsync(donationId, crisisEventId, page, pageSize, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Lists allocations for a specific donation.</summary>
    [HttpGet("{id:guid}/allocations")]
    [Authorize(Policy = Policies.ViewDonations)]
    [ProducesResponseType(typeof(IReadOnlyList<DonationAllocationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DonationAllocationDto>>> ListForDonation(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _donations.ListAllocationsAsync(id, null, page, pageSize, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Allocates a donation to a crisis event or resource allocation (DonorOfficer).</summary>
    [HttpPost("{id:guid}/allocations")]
    [Authorize(Policy = Policies.ManageDonations)]
    [ProducesResponseType(typeof(DonationAllocationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DonationAllocationDto>> Allocate(
        Guid id,
        [FromBody] CreateDonationAllocationRequest req,
        CancellationToken ct)
    {
        var created = await _donations.AllocateDonationAsync(ActorId, id, req, Ip, ct);
        return CreatedAtAction(nameof(ListForDonation), new { id }, created);
    }

    /// <summary>Lists campaign expenditures.</summary>
    [HttpGet("expenditures")]
    [Authorize(Policy = Policies.ViewDonations)]
    [ProducesResponseType(typeof(IReadOnlyList<ExpenditureDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExpenditureDto>>> ListExpenditures(
        [FromQuery] Guid? campaignId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _donations.ListExpendituresAsync(campaignId, page, pageSize, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Public transparency report for a campaign: totals raised, allocated, and spent without exposing anonymous donor PII.</summary>
    [HttpGet("transparency/{campaignId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CampaignTransparencyDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CampaignTransparencyDto>> GetTransparency(Guid campaignId, CancellationToken ct)
        => Ok(await _donations.GetCampaignTransparencyAsync(campaignId, ct));
}
