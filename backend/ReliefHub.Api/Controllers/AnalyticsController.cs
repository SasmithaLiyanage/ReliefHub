using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Analytics;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Api.Controllers;

/// <summary>Operational KPIs, analytics overview, timeseries snapshots, demand forecasting, CSV export, and SitRep generation.</summary>
[ApiController]
[Route("api/analytics")]
[Authorize(Policy = Policies.ViewAnalytics)]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analytics;

    public AnalyticsController(IAnalyticsService analytics) => _analytics = analytics;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Computes real-time operational KPIs.</summary>
    [HttpGet("kpis")]
    [ProducesResponseType(typeof(KpiDataDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<KpiDataDto>> GetKpis([FromQuery] Guid? crisisEventId, CancellationToken ct)
        => Ok(await _analytics.GetKpisAsync(crisisEventId, ct));

    /// <summary>Returns operational analytics overview including category/status/day breakdowns, response latency, shelter occupancy, and AI override rate.</summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(AnalyticsOverviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AnalyticsOverviewDto>> GetOverview(
        [FromQuery] string range = "7d",
        [FromQuery] Guid? crisisEventId = null,
        CancellationToken ct = default)
        => Ok(await _analytics.GetOverviewAsync(range, crisisEventId, ct));

    /// <summary>Returns hourly KPI snapshot timeseries for a requested metric.</summary>
    [HttpGet("timeseries")]
    [ProducesResponseType(typeof(IReadOnlyList<TimeseriesPointDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<TimeseriesPointDto>>> GetTimeseries(
        [FromQuery] string metric = "open_cases",
        [FromQuery] Guid? crisisEventId = null,
        [FromQuery] int days = 7,
        CancellationToken ct = default)
        => Ok(await _analytics.GetTimeseriesAsync(metric, crisisEventId, days, ct));

    /// <summary>Returns a 14-day moving-average / exponential-smoothing demand forecast optionally filtered by category.</summary>
    [HttpGet("forecast")]
    [ProducesResponseType(typeof(IReadOnlyList<DemandForecastDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DemandForecastDto>>> GetForecast(
        [FromQuery] string? category = null,
        [FromQuery] int horizonDays = 14,
        CancellationToken ct = default)
        => Ok(await _analytics.GetForecastAsync(category, horizonDays, ct));

    /// <summary>Exports operational assistance request analytics as a CSV dataset.</summary>
    [HttpGet("export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportCsv([FromQuery] Guid? crisisEventId, CancellationToken ct)
    {
        var (bytes, fileName) = await _analytics.ExportCsvAsync(crisisEventId, ct);
        return File(bytes, "text/csv", fileName);
    }

    /// <summary>Generates an official Situation Report (SitRep) using AI with deterministic template fallback (EmergencyCoordinator).</summary>
    [HttpPost("sitrep")]
    [Authorize(Policy = Policies.ApproveCriticalActions)]
    [ProducesResponseType(typeof(SitrepResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SitrepResponseDto>> GenerateSitrep([FromBody] GenerateSitrepRequest req, CancellationToken ct)
        => Ok(await _analytics.GenerateSitrepAsync(ActorId, req, Ip, ct));
}
