using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using ReliefHub.Api.Hubs;
using ReliefHub.Api.Security;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Requests;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>
/// AI Decision Support and Human-in-the-Loop (HITL) governance controller.
/// Provides explainable recommendation review, override tracking, and audit statistics.
/// </summary>
[ApiController]
[Route("api/ai")]
[Authorize]
public class AiController : ControllerBase
{
    private readonly IAiDecisionService _aiService;
    private readonly IHubContext<OperationsHub>? _hubContext;

    public AiController(IAiDecisionService aiService, IHubContext<OperationsHub>? hubContext = null)
    {
        _aiService = aiService;
        _hubContext = hubContext;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? throw new AppException(401, "User ID claim missing."));

    private string CurrentUserName => User.FindFirst("name")?.Value ?? User.FindFirst(ClaimTypes.Name)?.Value ?? "Staff Officer";

    private UserRole CurrentUserRole
    {
        get
        {
            var roleClaim = User.FindFirst("role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value;
            return Enum.TryParse<UserRole>(roleClaim, true, out var role) ? role : UserRole.Citizen;
        }
    }

    /// <summary>
    /// Query AI recommendations awaiting human review.
    /// </summary>
    [HttpGet("recommendations")]
    [Authorize(Policy = Policies.ReviewAiRecommendations)]
    [ProducesResponseType(typeof(IReadOnlyList<AiRecommendationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AiRecommendationDto>>> GetRecommendations(
        [FromQuery] Guid? requestId,
        [FromQuery] string? status,
        [FromQuery] string? type,
        CancellationToken ct)
    {
        var items = await _aiService.GetRecommendationsAsync(requestId, status, type, ct);
        return Ok(items);
    }

    /// <summary>
    /// Get a single AI recommendation by its identifier.
    /// </summary>
    [HttpGet("recommendations/{id:guid}")]
    [Authorize(Policy = Policies.ReviewAiRecommendations)]
    [ProducesResponseType(typeof(AiRecommendationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiRecommendationDto>> GetRecommendationById(Guid id, CancellationToken ct)
    {
        var item = await _aiService.GetRecommendationByIdAsync(id, ct);
        return Ok(item);
    }

    /// <summary>
    /// Submit a Human-in-the-Loop decision (Approve, Modify, Reject, Defer).
    /// Approving or Modifying applies the recommendation effect atomically.
    /// </summary>
    [HttpPost("recommendations/{id:guid}/decision")]
    [Authorize(Policy = Policies.ReviewAiRecommendations)]
    [ProducesResponseType(typeof(HumanDecisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HumanDecisionDto>> MakeDecision(
        Guid id,
        [FromBody] DecisionRequestDto dto,
        CancellationToken ct)
    {
        var result = await _aiService.MakeDecisionAsync(
            id, dto, CurrentUserId, CurrentUserName, CurrentUserRole, ct);

        return Ok(result);
    }

    /// <summary>
    /// Retrieve paged immutable AI governance audit logs.
    /// </summary>
    [HttpGet("audit")]
    [Authorize(Policy = Policies.ViewAnalytics)]
    [ProducesResponseType(typeof(PagedResult<AuditEventDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditEventDto>>> GetAuditLogs(
        [FromQuery] AiAuditFilterParams filters,
        CancellationToken ct)
    {
        var result = await _aiService.GetAiAuditsAsync(filters, ct);
        Response.Headers.Append("X-Total-Count", result.TotalCount.ToString());
        return Ok(result);
    }

    /// <summary>
    /// Summary metrics for AI health, human override rates, and fallback usage.
    /// </summary>
    [HttpGet("stats")]
    [Authorize(Policy = Policies.ReviewAiRecommendations)]
    [ProducesResponseType(typeof(AiStatsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AiStatsDto>> GetStats(CancellationToken ct)
    {
        var stats = await _aiService.GetAiStatsAsync(ct);
        return Ok(stats);
    }

    /// <summary>
    /// Run real-time AI triage (via Gemini API with fallback) for an assistance request.
    /// </summary>
    [HttpPost("recommendations/analyze/{requestId:guid}")]
    [Authorize(Policy = Policies.ReviewAiRecommendations)]
    [ProducesResponseType(typeof(AiRecommendationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<AiRecommendationDto>> AnalyzeRequestRealtime(Guid requestId, CancellationToken ct)
        => ReanalyseRequest(requestId, ct);

    /// <summary>
    /// Re-run real-time Gemini AI priority analysis for an assistance request.
    /// </summary>
    [HttpPost("requests/{id:guid}/reanalyse")]
    [Authorize(Policy = Policies.ReviewAiRecommendations)]
    [ProducesResponseType(typeof(AiRecommendationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiRecommendationDto>> ReanalyseRequest(Guid id, CancellationToken ct)
    {
        var rec = await _aiService.AnalyzeRequestRealtimeAsync(id, ct);

        if (_hubContext != null)
        {
            try
            {
                await _hubContext.Clients.All.SendAsync("AiRecommendationCreated", new
                {
                    id = rec.Id,
                    requestId = rec.RequestId,
                    recommendedPriority = rec.RecommendedPriority,
                    urgencyScore = rec.UrgencyScore,
                    confidence = rec.Confidence,
                    isFallbackRule = rec.IsFallbackRule
                }, ct);
            }
            catch
            {
                // Non-fatal broadcast failure
            }
        }

        return Ok(rec);
    }

    /// <summary>
    /// Diagnostics endpoint exposing Gemini AI configuration status and 1-hour call telemetry.
    /// </summary>
    [HttpGet("health")]
    [Authorize(Policy = Policies.AdminAccess)]
    [ProducesResponseType(typeof(AiHealthDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AiHealthDto>> GetHealth(CancellationToken ct)
    {
        var health = await _aiService.GetHealthAsync(ct);
        return Ok(health);
    }
}
