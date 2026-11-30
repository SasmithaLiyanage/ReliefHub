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
/// Controller for managing humanitarian relief assistance requests,
/// evidence file attachments, and status workflow transitions.
/// </summary>
[ApiController]
[Route("api/requests")]
[Authorize]
public class RequestsController : ControllerBase
{
    private readonly IAssistanceRequestService _requestService;
    private readonly IHubContext<OperationsHub> _hubContext;

    public RequestsController(IAssistanceRequestService requestService, IHubContext<OperationsHub> hubContext)
    {
        _requestService = requestService;
        _hubContext = hubContext;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? throw new AppException(401, "User ID claim missing."));

    private UserRole CurrentUserRole
    {
        get
        {
            var roleClaim = User.FindFirst("role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value;
            return Enum.TryParse<UserRole>(roleClaim, true, out var role) ? role : UserRole.Citizen;
        }
    }

    /// <summary>
    /// Submit a new assistance request. Requires an Idempotency-Key header to prevent duplicate submissions.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AssistanceRequestDto>> Create(
        [FromBody] CreateAssistanceRequestDto dto,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var result = await _requestService.CreateAsync(dto, CurrentUserId, idempotencyKey, ct);
        
        try
        {
            await _hubContext.Clients.All.SendAsync("RequestCreated", new
            {
                id = result.Id,
                referenceNumber = result.ReferenceNumber,
                category = result.Category,
                priority = result.Priority,
                crisisEventId = result.CrisisEventId
            }, ct);
        }
        catch
        {
            // Logging or ignore real-time dispatch failure so HTTP response succeeds
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    /// <summary>
    /// Upload evidence file (JPG, PNG, PDF up to 5 MB) validated against magic bytes.
    /// </summary>
    [HttpPost("{id:guid}/evidence")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(EvidenceDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EvidenceDto>> UploadEvidence(
        Guid id,
        IFormFile file,
        CancellationToken ct)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest("File must be provided.");
        }

        using var stream = file.OpenReadStream();
        var result = await _requestService.UploadEvidenceAsync(
            id, stream, file.FileName, file.ContentType, file.Length, CurrentUserId, CurrentUserRole, ct);

        return CreatedAtAction(nameof(GetEvidence), new { id, evidenceId = result.Id }, result);
    }

    /// <summary>
    /// Download or stream an authorized evidence file.
    /// </summary>
    [HttpGet("{id:guid}/evidence/{evidenceId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEvidence(Guid id, Guid evidenceId, CancellationToken ct)
    {
        var (stream, contentType, fileName) = await _requestService.DownloadEvidenceAsync(
            id, evidenceId, CurrentUserId, CurrentUserRole, ct);

        return File(stream, contentType, fileName);
    }

    /// <summary>
    /// Retrieve requests submitted by the logged-in citizen.
    /// </summary>
    [HttpGet("mine")]
    [ProducesResponseType(typeof(IReadOnlyList<AssistanceRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssistanceRequestDto>>> GetMine(CancellationToken ct)
    {
        var items = await _requestService.GetMineAsync(CurrentUserId, ct);
        return Ok(items);
    }

    /// <summary>
    /// Staff endpoint: Search, filter, and paginate through assistance requests.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AssistanceRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AssistanceRequestDto>>> List(
        [FromQuery] RequestFilterParams filters,
        CancellationToken ct)
    {
        var result = await _requestService.ListAsync(filters, ct);
        Response.Headers.Append("X-Total-Count", result.TotalCount.ToString());
        return Ok(result);
    }

    /// <summary>
    /// Retrieve a single assistance request with its full timeline.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssistanceRequestDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _requestService.GetByIdAsync(id, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Track an assistance request by its human-readable reference number.
    /// </summary>
    [HttpGet("track/{referenceNumber}")]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssistanceRequestDto>> Track(string referenceNumber, CancellationToken ct)
    {
        var result = await _requestService.GetByReferenceNumberAsync(referenceNumber, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Transition request status using the state machine.
    /// </summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Policy = Policies.ManageRequests)]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssistanceRequestDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateStatusDto dto,
        CancellationToken ct)
    {
        var result = await _requestService.UpdateStatusAsync(id, dto, CurrentUserId, CurrentUserRole, ct);

        try
        {
            await _hubContext.Clients.All.SendAsync("RequestStatusChanged", new
            {
                id = result.Id,
                referenceNumber = result.ReferenceNumber,
                to = result.Status.ToString(),
                status = result.Status.ToString()
            }, ct);
        }
        catch
        {
            // Ignore real-time broadcast error
        }

        return Ok(result);
    }

    /// <summary>
    /// Assign a request to a case manager or team.
    /// </summary>
    [HttpPost("{id:guid}/assign")]
    [Authorize(Policy = Policies.ManageRequests)]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssistanceRequestDto>> Assign(
        Guid id,
        [FromBody] AssignRequestDto dto,
        CancellationToken ct)
    {
        var result = await _requestService.AssignAsync(id, dto, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Escalate a request to Critical priority and notify emergency coordinator.
    /// </summary>
    [HttpPost("{id:guid}/escalate")]
    [Authorize(Policy = Policies.ManageRequests)]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssistanceRequestDto>> Escalate(
        Guid id,
        [FromBody] EscalateRequestDto dto,
        CancellationToken ct)
    {
        var result = await _requestService.EscalateAsync(id, dto, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Critical Action: Merge a duplicate request into a target primary request.
    /// </summary>
    [HttpPost("{id:guid}/merge")]
    [Authorize(Policy = Policies.ApproveCriticalActions)]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssistanceRequestDto>> Merge(
        Guid id,
        [FromBody] MergeRequestDto dto,
        CancellationToken ct)
    {
        var result = await _requestService.MergeAsync(id, dto, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Close an assistance request. Citizens may close their own request only if submitted.
    /// </summary>
    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssistanceRequestDto>> Close(
        Guid id,
        [FromBody] EscalateRequestDto? dto,
        CancellationToken ct)
    {
        var result = await _requestService.CloseAsync(id, dto?.Note, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Reject an assistance request.
    /// </summary>
    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Policies.ManageRequests)]
    [ProducesResponseType(typeof(AssistanceRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssistanceRequestDto>> Reject(
        Guid id,
        [FromBody] EscalateRequestDto? dto,
        CancellationToken ct)
    {
        var result = await _requestService.RejectAsync(id, dto?.Note, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Review a duplicate candidate flag (mark as merged or kept_separate).
    /// </summary>
    [HttpPut("duplicates/{flagId:guid}")]
    [Authorize(Policy = Policies.ManageRequests)]
    [ProducesResponseType(typeof(DuplicateFlagDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DuplicateFlagDto>> UpdateDuplicateFlag(
        Guid flagId,
        [FromBody] UpdateDuplicateFlagDto dto,
        CancellationToken ct)
    {
        var result = await _requestService.UpdateDuplicateFlagAsync(flagId, dto, CurrentUserId, CurrentUserRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Citizen feedback submission for fulfilled or delivered relief.
    /// </summary>
    [HttpPost("{id:guid}/feedback")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SubmitFeedback(
        Guid id,
        [FromBody] FeedbackDto dto,
        CancellationToken ct)
    {
        await _requestService.SubmitFeedbackAsync(id, dto, CurrentUserId, ct);
        return StatusCode(StatusCodes.Status201Created, new { message = "Feedback submitted successfully." });
    }
}
