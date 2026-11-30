using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Api.Controllers;

/// <summary>
/// Operational logistics summary dashboard endpoint (Phase 3.7 / API Contract).
/// Returns real-time aggregate metrics across warehouses, inventory, allocations, dispatches, and partner requests.
/// </summary>
[ApiController]
[Route("api/logistics")]
[Authorize]
public class LogisticsController : ControllerBase
{
    private readonly ILogisticsSummaryService _summaryService;

    public LogisticsController(ILogisticsSummaryService summaryService)
    {
        _summaryService = summaryService;
    }

    /// <summary>
    /// Returns high-level operational metrics and inventory summary for dashboard visualizations.
    /// </summary>
    [HttpGet("summary")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(LogisticsSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LogisticsSummaryDto>> GetSummary(
        [FromQuery] Guid? crisisEventId,
        CancellationToken ct)
    {
        var summary = await _summaryService.GetSummaryAsync(crisisEventId, ct);
        return Ok(summary);
    }
}
