using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Volunteers;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Volunteer registration, verification, task CRUD, assignment lifecycle, matching, and mobilization.</summary>
[ApiController]
[Route("api/volunteers")]
public class VolunteersController : ControllerBase
{
    private readonly IVolunteerService _volunteers;

    public VolunteersController(IVolunteerService volunteers) => _volunteers = volunteers;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists registered volunteers with filtering, sorting, and pagination.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(IReadOnlyList<VolunteerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<VolunteerDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] VolunteerStatus? status,
        [FromQuery] VerificationStatus? verificationStatus,
        [FromQuery] string? skill,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _volunteers.ListAsync(
            new VolunteerFilterQuery(crisisEventId, status, verificationStatus, skill, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Gets the current authenticated user's volunteer profile.</summary>
    [HttpGet("me")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerDto>> GetMine(CancellationToken ct)
        => Ok(await _volunteers.GetMineAsync(ActorId, ct));

    /// <summary>Gets the signed-in volunteer's Go Online / Go Offline state.</summary>
    [HttpGet("me/status")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerOnlineStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerOnlineStatusDto>> GetMyStatus(CancellationToken ct)
        => Ok(await _volunteers.GetMyOnlineStatusAsync(ActorId, ct));

    /// <summary>Goes online (eligible for new opportunities/invitations) or offline. Never cancels accepted assignments.</summary>
    [HttpPut("me/status")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerOnlineStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VolunteerOnlineStatusDto>> SetMyStatus([FromBody] UpdateVolunteerOnlineStatusRequest req, CancellationToken ct)
        => Ok(await _volunteers.SetMyOnlineStatusAsync(ActorId, req, Ip, ct));

    /// <summary>Lists open volunteer tasks the signed-in volunteer can review and choose to accept.</summary>
    [HttpGet("opportunities")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerOpportunitiesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerOpportunitiesDto>> ListOpportunities(CancellationToken ct)
        => Ok(await _volunteers.ListMyOpportunitiesAsync(ActorId, ct));

    /// <summary>Signs the volunteer up for an open opportunity after they have reviewed it.</summary>
    [HttpPost("opportunities/{taskId:guid}/accept")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(MyVolunteerAssignmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MyVolunteerAssignmentDto>> AcceptOpportunity(Guid taskId, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _volunteers.AcceptOpportunityAsync(ActorId, taskId, Ip, ct));

    /// <summary>Declines an open opportunity so it is no longer shown to this volunteer.</summary>
    [HttpPost("opportunities/{taskId:guid}/decline")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeclineOpportunity(Guid taskId, CancellationToken ct)
    {
        await _volunteers.DeclineOpportunityAsync(ActorId, taskId, Ip, ct);
        return NoContent();
    }

    /// <summary>Lists the signed-in volunteer's invitations, active assignments, and completed contributions.</summary>
    [HttpGet("assignments/mine")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(IReadOnlyList<MyVolunteerAssignmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<MyVolunteerAssignmentDto>>> ListMyAssignments(CancellationToken ct)
        => Ok(await _volunteers.ListMyAssignmentsAsync(ActorId, ct));

    /// <summary>Gets a volunteer profile by ID (coordinator or self).</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _volunteers.GetByIdAsync(ActorId, id, ct));

    /// <summary>Registers the authenticated user as a pending volunteer with skills and weekly availability.</summary>
    [HttpPost("register")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VolunteerDto>> Register([FromBody] RegisterVolunteerRequest req, CancellationToken ct)
    {
        var created = await _volunteers.RegisterAsync(ActorId, req, Ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Updates a volunteer's skills and proficiency levels.</summary>
    [HttpPut("{id:guid}/skills")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerDto>> UpdateSkills(Guid id, [FromBody] UpdateVolunteerSkillsRequest req, CancellationToken ct)
        => Ok(await _volunteers.UpdateSkillsAsync(ActorId, id, req, Ip, ct));

    /// <summary>Updates a volunteer's weekly recurring availability slots.</summary>
    [HttpPut("{id:guid}/availability")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VolunteerDto>> UpdateAvailability(Guid id, [FromBody] UpdateVolunteerAvailabilityRequest req, CancellationToken ct)
        => Ok(await _volunteers.UpdateAvailabilityAsync(ActorId, id, req, Ip, ct));

    /// <summary>Verifies or rejects a volunteer profile (VolunteerCoordinator or EmergencyCoordinator).</summary>
    [HttpPut("{id:guid}/verify")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(VolunteerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VolunteerDto>> Verify(Guid id, [FromBody] VerifyVolunteerRequest req, CancellationToken ct)
        => Ok(await _volunteers.VerifyAsync(ActorId, id, req, Ip, ct));

    /// <summary>Lists volunteer tasks with filtering, sorting, and pagination.</summary>
    [HttpGet("tasks")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(IReadOnlyList<VolunteerTaskDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<VolunteerTaskDto>>> ListTasks(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] VolunteerTaskStatus? status,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _volunteers.ListTasksAsync(
            new VolunteerTaskFilterQuery(crisisEventId, status, search, sortBy, sortDir, page, pageSize), ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Lists tasks assigned or offered to the currently authenticated volunteer.</summary>
    [HttpGet("tasks/mine")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(IReadOnlyList<VolunteerTaskDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<VolunteerTaskDto>>> ListMyTasks(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] VolunteerTaskStatus? status,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _volunteers.ListMyTasksAsync(
            ActorId,
            new VolunteerTaskFilterQuery(crisisEventId, status, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Gets a single volunteer task by ID.</summary>
    [HttpGet("tasks/{taskId:guid}")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerTaskDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerTaskDto>> GetTaskById(Guid taskId, CancellationToken ct)
        => Ok(await _volunteers.GetTaskByIdAsync(ActorId, taskId, ct));

    /// <summary>Creates a new volunteer task.</summary>
    [HttpPost("tasks")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(VolunteerTaskDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VolunteerTaskDto>> CreateTask([FromBody] CreateVolunteerTaskRequest req, CancellationToken ct)
    {
        var created = await _volunteers.CreateTaskAsync(ActorId, req, Ip, ct);
        return CreatedAtAction(nameof(GetTaskById), new { taskId = created.Id }, created);
    }

    /// <summary>Creates a task and offers it directly to the specified verified volunteer.</summary>
    [HttpPost("{id:guid}/tasks")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(VolunteerTaskDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VolunteerTaskDto>> CreateAndAssignTask(Guid id, [FromBody] CreateVolunteerTaskRequest req, CancellationToken ct)
    {
        var created = await _volunteers.CreateAndAssignTaskAsync(ActorId, id, req, Ip, ct);
        return CreatedAtAction(nameof(GetTaskById), new { taskId = created.Id }, created);
    }

    /// <summary>Updates an existing volunteer task.</summary>
    [HttpPut("tasks/{taskId:guid}")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(VolunteerTaskDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VolunteerTaskDto>> UpdateTask(Guid taskId, [FromBody] UpdateVolunteerTaskRequest req, CancellationToken ct)
        => Ok(await _volunteers.UpdateTaskAsync(ActorId, taskId, req, Ip, ct));

    /// <summary>Deletes or cancels a volunteer task.</summary>
    [HttpDelete("tasks/{taskId:guid}")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTask(Guid taskId, CancellationToken ct)
    {
        await _volunteers.DeleteTaskAsync(ActorId, taskId, Ip, ct);
        return NoContent();
    }

    /// <summary>Updates a volunteer task's status (assignee or coordinator).</summary>
    [HttpPut("tasks/{taskId:guid}/status")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(VolunteerTaskDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerTaskDto>> UpdateTaskStatus(Guid taskId, [FromBody] UpdateTaskStatusRequest req, CancellationToken ct)
        => Ok(await _volunteers.UpdateTaskStatusAsync(ActorId, taskId, req, Ip, ct));

    /// <summary>Lists assignment offers and statuses for a task.</summary>
    [HttpGet("tasks/{taskId:guid}/assignments")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(IReadOnlyList<TaskAssignmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<TaskAssignmentDto>>> ListAssignments(Guid taskId, CancellationToken ct)
        => Ok(await _volunteers.ListTaskAssignmentsAsync(ActorId, taskId, ct));

    /// <summary>Offers a task assignment to a verified volunteer.</summary>
    [HttpPost("tasks/{taskId:guid}/assignments")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(TaskAssignmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TaskAssignmentDto>> OfferAssignment(Guid taskId, [FromBody] OfferTaskAssignmentRequest req, CancellationToken ct)
    {
        var created = await _volunteers.OfferAssignmentAsync(ActorId, taskId, req, Ip, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Accepts an offered task assignment.</summary>
    [HttpPost("assignments/{assignmentId:guid}/accept")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(TaskAssignmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TaskAssignmentDto>> AcceptAssignment(Guid assignmentId, CancellationToken ct)
        => Ok(await _volunteers.AcceptAssignmentAsync(ActorId, assignmentId, Ip, ct));

    /// <summary>Declines an offered task assignment.</summary>
    [HttpPost("assignments/{assignmentId:guid}/decline")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(TaskAssignmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TaskAssignmentDto>> DeclineAssignment(Guid assignmentId, CancellationToken ct)
        => Ok(await _volunteers.DeclineAssignmentAsync(ActorId, assignmentId, Ip, ct));

    /// <summary>Completes an accepted task assignment and records hours worked.</summary>
    [HttpPost("assignments/{assignmentId:guid}/complete")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(TaskAssignmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TaskAssignmentDto>> CompleteAssignment(Guid assignmentId, [FromBody] CompleteTaskAssignmentRequest req, CancellationToken ct)
        => Ok(await _volunteers.CompleteAssignmentAsync(ActorId, assignmentId, req, Ip, ct));

    /// <summary>Ranks verified volunteers via IVolunteerMatchingStrategy and creates a pending AiRecommendation for human approval.</summary>
    [HttpGet("match")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(VolunteerMatchResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VolunteerMatchResponseDto>> Match([FromQuery] Guid taskId, CancellationToken ct)
        => Ok(await _volunteers.MatchAsync(ActorId, taskId, Ip, ct));

    /// <summary>Human approval of a pending VolunteerMatch AI recommendation, creating the TaskAssignment offer.</summary>
    [HttpPost("match/{recommendationId:guid}/approve")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(TaskAssignmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TaskAssignmentDto>> ApproveMatch(
        Guid recommendationId,
        [FromBody] ApproveVolunteerMatchRequest? req,
        CancellationToken ct)
    {
        var assignment = await _volunteers.ApproveMatchAsync(ActorId, recommendationId, req, Ip, ct);
        return StatusCode(StatusCodes.Status201Created, assignment);
    }

    /// <summary>Sends an emergency volunteer mobilization broadcast across specified channels.</summary>
    [HttpPost("mobilize")]
    [Authorize(Policy = Policies.ManageVolunteers)]
    [ProducesResponseType(typeof(MobilizationCommunicationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<MobilizationCommunicationDto>> Mobilize([FromBody] MobilizeVolunteersRequest req, CancellationToken ct)
        => Ok(await _volunteers.MobilizeAsync(ActorId, req, Ip, ct));
}
