using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Donations;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Api.Controllers;

/// <summary>Donor profile registration and listing.</summary>
[ApiController]
[Route("api/donors")]
public class DonorsController : ControllerBase
{
    private readonly IDonationService _donations;

    public DonorsController(IDonationService donations) => _donations = donations;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists registered donors (DonorOfficer or SystemAdmin).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ViewDonations)]
    [ProducesResponseType(typeof(IReadOnlyList<DonorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<DonorDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _donations.ListDonorsAsync(search, page, pageSize, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Registers a donor profile for the authenticated user or partner organisation.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(DonorDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DonorDto>> Register([FromBody] RegisterDonorRequest req, CancellationToken ct)
    {
        var created = await _donations.RegisterDonorAsync(ActorId, req, Ip, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
