using System.Globalization;
using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.DTOs.Volunteers;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

/// <summary>
/// Application service managing volunteer registration, skills, availability, coordinator verification,
/// task CRUD, offer/accept/decline/complete assignment lifecycle, strategy-driven matching, and mobilization.
/// </summary>
public partial class VolunteerService : IVolunteerService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string OfflineVolunteerMessage =
        "This volunteer is currently offline and is not accepting new volunteer opportunities.";

    private readonly IVolunteerRepository _volunteers;
    private readonly IUserRepository _users;
    private readonly IModuleDContextRepository _contextRepo;
    private readonly IAiRecommendationRepository _recommendations;
    private readonly IVolunteerMatchingStrategy _matchingStrategy;
    private readonly IMapService _mapService;
    private readonly IAuditService _audit;
    private readonly IDomainEventPublisher _events;
    private readonly IUnitOfWork _uow;

    public VolunteerService(
        IVolunteerRepository volunteers,
        IUserRepository users,
        IModuleDContextRepository contextRepo,
        IAiRecommendationRepository recommendations,
        IVolunteerMatchingStrategy matchingStrategy,
        IMapService mapService,
        IAuditService audit,
        IDomainEventPublisher events,
        IUnitOfWork uow)
    {
        _volunteers = volunteers;
        _users = users;
        _contextRepo = contextRepo;
        _recommendations = recommendations;
        _matchingStrategy = matchingStrategy;
        _mapService = mapService;
        _audit = audit;
        _events = events;
        _uow = uow;
    }

    public async Task<PagedResult<VolunteerDto>> ListAsync(VolunteerFilterQuery query, CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var volunteers = await _volunteers.ListAsync(ct);
        var users = (await _users.ListAsync(ct)).ToDictionary(u => u.Id);
        var skillsById = (await _volunteers.ListSkillsAsync(ct)).ToDictionary(s => s.Id);
        var vSkills = (await _volunteers.GetAllVolunteerSkillsAsync(ct))
            .GroupBy(vs => vs.VolunteerId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<VolunteerSkill>)g.ToList());
        var avails = (await _volunteers.GetAllAvailabilitiesAsync(ct))
            .GroupBy(a => a.VolunteerId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<VolunteerAvailability>)g.ToList());
        var assignments = (await _volunteers.GetAllAssignmentsAsync(ct))
            .GroupBy(a => a.VolunteerId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<TaskAssignment>)g.ToList());

        var dtos = volunteers.Select(v => BuildVolunteerDto(v, users, skillsById, vSkills, avails, assignments));

        if (query.CrisisEventId.HasValue)
            dtos = dtos.Where(v => v.CrisisEventId == query.CrisisEventId.Value);

        if (query.Status.HasValue)
            dtos = dtos.Where(v => v.Status == query.Status.Value);

        if (query.VerificationStatus.HasValue)
            dtos = dtos.Where(v => v.VerificationStatus == query.VerificationStatus.Value);

        if (!string.IsNullOrWhiteSpace(query.Skill))
        {
            var sk = query.Skill.Trim();
            dtos = dtos.Where(v => v.Skills.Any(s => s.Contains(sk, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            dtos = dtos.Where(v =>
                v.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                v.Email.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = dtos.ToList();
        var desc = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<VolunteerDto> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "completedtasks" => desc ? list.OrderByDescending(v => v.CompletedTasks) : list.OrderBy(v => v.CompletedTasks),
            "rating" => desc ? list.OrderByDescending(v => v.Rating) : list.OrderBy(v => v.Rating),
            "status" => desc ? list.OrderByDescending(v => v.Status) : list.OrderBy(v => v.Status),
            _ => desc ? list.OrderByDescending(v => v.Name) : list.OrderBy(v => v.Name)
        };

        var items = sorted.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<VolunteerDto>(items, list.Count, page, pageSize);
    }

    public async Task<VolunteerDto> GetByIdAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await _volunteers.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Volunteer not found.");

        if (volunteer.UserId != actor.Id &&
            actor.Role is not (UserRole.VolunteerCoordinator or UserRole.EmergencyCoordinator or UserRole.SystemAdmin))
        {
            throw new AppException(403, "You are not authorized to view this volunteer profile.");
        }

        return await LoadSingleVolunteerDtoAsync(volunteer, ct);
    }

    public async Task<VolunteerDto> GetMineAsync(Guid actorId, CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await _volunteers.GetByUserIdAsync(actorId, ct)
            ?? throw new AppException(404, "Volunteer profile not found for current user.");

        return await LoadSingleVolunteerDtoAsync(volunteer, ct);
    }

    public async Task<VolunteerDto> RegisterAsync(
        Guid actorId,
        RegisterVolunteerRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        if (await _volunteers.GetByUserIdAsync(actor.Id, ct) is not null)
            throw new AppException(409, "User is already registered as a volunteer.");

        if (req.CrisisEventId.HasValue && await _contextRepo.GetCrisisByIdAsync(req.CrisisEventId.Value, ct) is null)
            throw new AppException(404, "Crisis event not found.");

        var slots = ParseAvailabilitySlots(req.Availability);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var now = DateTime.UtcNow;
            var volunteer = new Volunteer
            {
                UserId = actor.Id,
                CrisisEventId = req.CrisisEventId,
                Phone = req.Phone.Trim(),
                HomeLatitude = req.Location.Lat,
                HomeLongitude = req.Location.Lng,
                AddressText = string.IsNullOrWhiteSpace(req.Location.Address) ? null : req.Location.Address.Trim(),
                District = string.IsNullOrWhiteSpace(req.Location.District) ? null : req.Location.District.Trim(),
                Province = string.IsNullOrWhiteSpace(req.Location.Province) ? null : req.Location.Province.Trim(),
                MaxTravelKm = req.MaxTravelKm,
                Languages = req.Languages is { Count: > 0 }
                    ? string.Join(',', req.Languages.Select(l => l.Trim().ToLowerInvariant()).Distinct())
                    : "en,si",
                VerificationStatus = VerificationStatus.Pending,
                Status = VolunteerStatus.Unavailable,
                CreatedAtUtc = now
            };

            await _volunteers.AddAsync(volunteer, innerCt);

            var vSkills = await ResolveVolunteerSkillsAsync(volunteer.Id, req.Skills, innerCt);
            await _volunteers.ReplaceVolunteerSkillsAsync(volunteer.Id, vSkills, innerCt);

            foreach (var s in slots)
                s.VolunteerId = volunteer.Id;
            await _volunteers.ReplaceAvailabilitiesAsync(volunteer.Id, slots, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_REGISTERED", "Volunteer", volunteer.Id.ToString(),
                $"Volunteer profile registered for {actor.FullName} (pending verification).",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new VolunteerVerificationChangedEvent(volunteer.Id, actor.Id, VerificationStatus.Pending, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await LoadSingleVolunteerDtoAsync(volunteer, innerCt);
        }, ct);
    }

    public async Task<VolunteerDto> UpdateSkillsAsync(
        Guid actorId,
        Guid volunteerId,
        UpdateVolunteerSkillsRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await _volunteers.GetByIdAsync(volunteerId, ct)
            ?? throw new AppException(404, "Volunteer not found.");

        EnsureOwnerOrCoordinator(actor, volunteer);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var vSkills = await ResolveVolunteerSkillsAsync(volunteer.Id, req.Skills, innerCt);
            await _volunteers.ReplaceVolunteerSkillsAsync(volunteer.Id, vSkills, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_SKILLS_UPDATED", "Volunteer", volunteer.Id.ToString(),
                $"Updated {vSkills.Count} volunteer skills.",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await LoadSingleVolunteerDtoAsync(volunteer, innerCt);
        }, ct);
    }

    public async Task<VolunteerDto> UpdateAvailabilityAsync(
        Guid actorId,
        Guid volunteerId,
        UpdateVolunteerAvailabilityRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await _volunteers.GetByIdAsync(volunteerId, ct)
            ?? throw new AppException(404, "Volunteer not found.");

        EnsureOwnerOrCoordinator(actor, volunteer);
        var slots = ParseAvailabilitySlots(req.Availability);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            foreach (var s in slots) s.VolunteerId = volunteer.Id;
            await _volunteers.ReplaceAvailabilitiesAsync(volunteer.Id, slots, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_AVAILABILITY_UPDATED", "Volunteer", volunteer.Id.ToString(),
                $"Updated {slots.Count} weekly availability slots.",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await LoadSingleVolunteerDtoAsync(volunteer, innerCt);
        }, ct);
    }

    public async Task<VolunteerDto> VerifyAsync(
        Guid actorId,
        Guid volunteerId,
        VerifyVolunteerRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        if (req.Status == VerificationStatus.Pending)
            throw new AppException(422, "Verification decision must be 'verified' or 'rejected'.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var volunteer = await _volunteers.GetByIdAsync(volunteerId, innerCt)
                ?? throw new AppException(404, "Volunteer not found.");

            var now = DateTime.UtcNow;
            var prev = volunteer.VerificationStatus;

            volunteer.VerificationStatus = req.Status;
            volunteer.VerifiedByUserId = actor.Id;
            volunteer.VerifiedAtUtc = now;
            volunteer.Status = req.Status == VerificationStatus.Verified
                ? VolunteerStatus.Available
                : VolunteerStatus.Unavailable;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_VERIFIED", "Volunteer", volunteer.Id.ToString(),
                req.Notes ?? $"Volunteer verification set to {req.Status}.",
                originalValue: prev.ToString(),
                newValue: req.Status.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new VolunteerVerificationChangedEvent(volunteer.Id, volunteer.UserId, req.Status, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await LoadSingleVolunteerDtoAsync(volunteer, innerCt);
        }, ct);
    }

    public async Task<PagedResult<VolunteerTaskDto>> ListTasksAsync(VolunteerTaskFilterQuery query, CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var tasks = await _volunteers.ListTasksAsync(ct);
        return await FilterAndMapTasksAsync(tasks, query, page, pageSize, ct);
    }

    public async Task<PagedResult<VolunteerTaskDto>> ListMyTasksAsync(
        Guid actorId,
        VolunteerTaskFilterQuery query,
        CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await _volunteers.GetByUserIdAsync(actorId, ct)
            ?? throw new AppException(404, "Volunteer profile not found for current user.");

        var (page, pageSize) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var allTasks = await _volunteers.ListTasksAsync(ct);
        var assignments = await _volunteers.GetAllAssignmentsAsync(ct);
        var myTaskIds = assignments
            .Where(a => a.VolunteerId == volunteer.Id && a.Status != AssignmentStatus.Declined)
            .Select(a => a.VolunteerTaskId)
            .ToHashSet();

        var myTasks = allTasks.Where(t => myTaskIds.Contains(t.Id)).ToList();
        return await FilterAndMapTasksAsync(myTasks, query, page, pageSize, ct);
    }

    public async Task<VolunteerTaskDto> GetTaskByIdAsync(Guid actorId, Guid taskId, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var task = await _volunteers.GetTaskByIdAsync(taskId, ct)
            ?? throw new AppException(404, "Volunteer task not found.");

        if (actor.Role is not (UserRole.VolunteerCoordinator or UserRole.EmergencyCoordinator or UserRole.SystemAdmin))
        {
            var vol = await _volunteers.GetByUserIdAsync(actor.Id, ct);
            var assignments = await _volunteers.GetAssignmentsForTaskAsync(task.Id, ct);
            if (vol is null || !assignments.Any(a => a.VolunteerId == vol.Id))
                throw new AppException(403, "You are not authorized to view this volunteer task.");
        }

        return await MapSingleTaskDtoAsync(task, ct);
    }

    public async Task<VolunteerTaskDto> CreateTaskAsync(
        Guid actorId,
        CreateVolunteerTaskRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        return await CreateTaskInternalAsync(actor, req, assignVolunteerId: null, ip, ct);
    }

    public async Task<VolunteerTaskDto> CreateAndAssignTaskAsync(
        Guid actorId,
        Guid volunteerId,
        CreateVolunteerTaskRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        var volunteer = await _volunteers.GetByIdAsync(volunteerId, ct)
            ?? throw new AppException(404, "Volunteer not found.");

        if (volunteer.VerificationStatus != VerificationStatus.Verified)
            throw new AppException(422, "Only verified volunteers can be assigned tasks.");

        return await CreateTaskInternalAsync(actor, req, assignVolunteerId: volunteer.Id, ip, ct);
    }

    public async Task<VolunteerTaskDto> UpdateTaskAsync(
        Guid actorId,
        Guid taskId,
        UpdateVolunteerTaskRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var task = await _volunteers.GetTaskByIdAsync(taskId, innerCt)
                ?? throw new AppException(404, "Volunteer task not found.");

            var starts = req.StartsAtUtc ?? task.StartsAtUtc;
            var ends = req.EndsAtUtc ?? task.EndsAtUtc;
            if (ends <= starts)
                throw new AppException(422, "EndsAtUtc must be after StartsAtUtc.");

            Guid? skillId = req.RequiredSkillId;
            if (!skillId.HasValue && !string.IsNullOrWhiteSpace(req.RequiredSkillName))
                skillId = (await EnsureSkillAsync(req.RequiredSkillName, innerCt)).Id;

            task.Title = req.Title.Trim();
            task.Description = req.Description.Trim();
            task.Latitude = req.Location.Lat;
            task.Longitude = req.Location.Lng;
            task.AddressText = string.IsNullOrWhiteSpace(req.Location.Address) ? null : req.Location.Address.Trim();
            task.District = string.IsNullOrWhiteSpace(req.Location.District) ? null : req.Location.District.Trim();
            task.Province = string.IsNullOrWhiteSpace(req.Location.Province) ? null : req.Location.Province.Trim();
            task.RequiredSkillId = skillId ?? task.RequiredSkillId;
            task.VolunteersNeeded = req.VolunteersNeeded;
            task.StartsAtUtc = starts;
            task.EndsAtUtc = ends;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_TASK_UPDATED", "VolunteerTask", task.Id.ToString(),
                $"Updated task '{task.Title}'.",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await MapSingleTaskDtoAsync(task, innerCt);
        }, ct);
    }

    public async Task DeleteTaskAsync(Guid actorId, Guid taskId, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var task = await _volunteers.GetTaskByIdAsync(taskId, innerCt)
                ?? throw new AppException(404, "Volunteer task not found.");

            var assignments = await _volunteers.GetAssignmentsForTaskAsync(task.Id, innerCt);
            if (assignments.Count > 0)
            {
                task.Status = VolunteerTaskStatus.Cancelled;
            }
            else
            {
                _volunteers.RemoveTask(task);
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_TASK_CANCELLED", "VolunteerTask", task.Id.ToString(),
                $"Deleted/cancelled task '{task.Title}'.",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<VolunteerTaskDto> UpdateTaskStatusAsync(
        Guid actorId,
        Guid taskId,
        UpdateTaskStatusRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var task = await _volunteers.GetTaskByIdAsync(taskId, innerCt)
                ?? throw new AppException(404, "Volunteer task not found.");

            var assignments = await _volunteers.GetAssignmentsForTaskAsync(task.Id, innerCt);
            var isCoordinator = actor.Role is UserRole.VolunteerCoordinator or UserRole.EmergencyCoordinator;
            var actorVolunteer = await _volunteers.GetByUserIdAsync(actor.Id, innerCt);
            var ownAssignment = actorVolunteer is null
                ? null
                : assignments.FirstOrDefault(a => a.VolunteerId == actorVolunteer.Id);

            if (!isCoordinator && ownAssignment is null)
                throw new AppException(403, "Only an assigned volunteer or coordinator can update this task status.");

            var now = DateTime.UtcNow;
            var prev = task.Status;
            task.Status = req.Status;

            if (ownAssignment is not null)
            {
                if (req.Status is VolunteerTaskStatus.Accepted or VolunteerTaskStatus.InProgress &&
                    ownAssignment.Status == AssignmentStatus.Offered)
                {
                    if (actorVolunteer is not null && actorVolunteer.Status == VolunteerStatus.Unavailable)
                        throw new AppException(422, "You are currently offline. Go online to accept new volunteer assignments.");

                    ownAssignment.Status = AssignmentStatus.Accepted;
                    ownAssignment.RespondedAtUtc = now;
                    if (actorVolunteer is not null)
                        actorVolunteer.Status = VolunteerStatus.OnTask;
                }
                else if (req.Status == VolunteerTaskStatus.Completed)
                {
                    ownAssignment.Status = AssignmentStatus.Completed;
                    ownAssignment.CompletedAtUtc = now;
                    ownAssignment.HoursWorked = req.HoursWorked ?? ownAssignment.HoursWorked ?? 1m;
                    // Keep an offline volunteer offline; otherwise free them once no other work is active.
                    if (actorVolunteer is not null && actorVolunteer.Status != VolunteerStatus.Unavailable)
                    {
                        var otherActive = (await _volunteers.GetAllAssignmentsAsync(innerCt)).Any(a =>
                            a.VolunteerId == actorVolunteer.Id &&
                            a.Id != ownAssignment.Id &&
                            a.Status == AssignmentStatus.Accepted);
                        actorVolunteer.Status = otherActive ? VolunteerStatus.OnTask : VolunteerStatus.Available;
                    }
                }
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_TASK_STATUS_UPDATED", "VolunteerTask", task.Id.ToString(),
                $"Task status changed from {prev} to {req.Status}.",
                originalValue: prev.ToString(),
                newValue: req.Status.ToString(),
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await MapSingleTaskDtoAsync(task, innerCt);
        }, ct);
    }

    public async Task<IReadOnlyList<TaskAssignmentDto>> ListTaskAssignmentsAsync(
        Guid actorId,
        Guid taskId,
        CancellationToken ct = default)
    {
        await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);
        _ = await _volunteers.GetTaskByIdAsync(taskId, ct)
            ?? throw new AppException(404, "Volunteer task not found.");

        var assignments = await _volunteers.GetAssignmentsForTaskAsync(taskId, ct);
        var volunteers = (await _volunteers.ListAsync(ct)).ToDictionary(v => v.Id);
        var users = (await _users.ListAsync(ct)).ToDictionary(u => u.Id);

        return assignments.Select(a =>
        {
            var name = volunteers.TryGetValue(a.VolunteerId, out var v) && users.TryGetValue(v.UserId, out var u)
                ? u.FullName
                : "Volunteer";
            return MapAssignmentDto(a, name);
        }).ToList();
    }

    public async Task<TaskAssignmentDto> OfferAssignmentAsync(
        Guid actorId,
        Guid taskId,
        OfferTaskAssignmentRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var task = await _volunteers.GetTaskByIdAsync(taskId, innerCt)
                ?? throw new AppException(404, "Volunteer task not found.");

            if (task.Status is VolunteerTaskStatus.Cancelled or VolunteerTaskStatus.Completed)
                throw new AppException(409, $"Cannot offer assignments for a {task.Status} task.");

            var volunteer = await _volunteers.GetByIdAsync(req.VolunteerId, innerCt)
                ?? throw new AppException(404, "Volunteer not found.");

            if (volunteer.VerificationStatus != VerificationStatus.Verified)
                throw new AppException(422, "Only verified volunteers can be offered task assignments.");

            if (volunteer.Status == VolunteerStatus.Unavailable)
                throw new AppException(422, OfflineVolunteerMessage);

            var existing = await _volunteers.GetAssignmentAsync(taskId, req.VolunteerId, innerCt);
            if (existing is not null)
                throw new AppException(409, "Volunteer already has an assignment for this task.");

            var now = DateTime.UtcNow;
            var assignment = new TaskAssignment
            {
                VolunteerTaskId = task.Id,
                VolunteerId = volunteer.Id,
                Status = AssignmentStatus.Offered,
                AiRecommendationId = req.AiRecommendationId,
                OfferedAtUtc = now
            };
            await _volunteers.AddAssignmentAsync(assignment, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "TASK_ASSIGNMENT_OFFERED", "TaskAssignment", assignment.Id.ToString(),
                $"Offered task '{task.Title}' to volunteer {volunteer.Id}.",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new VolunteerTaskAssignedEvent(task.Id, assignment.Id, volunteer.Id, AssignmentStatus.Offered, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            var volUser = await _users.GetByIdAsync(volunteer.UserId, innerCt);
            return MapAssignmentDto(assignment, volUser?.FullName ?? "Volunteer");
        }, ct);
    }

    public Task<TaskAssignmentDto> AcceptAssignmentAsync(Guid actorId, Guid assignmentId, string? ip, CancellationToken ct = default)
        => RespondToAssignmentAsync(actorId, assignmentId, accept: true, ip, ct);

    public Task<TaskAssignmentDto> DeclineAssignmentAsync(Guid actorId, Guid assignmentId, string? ip, CancellationToken ct = default)
        => RespondToAssignmentAsync(actorId, assignmentId, accept: false, ip, ct);

    public async Task<TaskAssignmentDto> CompleteAssignmentAsync(
        Guid actorId,
        Guid assignmentId,
        CompleteTaskAssignmentRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var assignment = await _volunteers.GetAssignmentByIdAsync(assignmentId, innerCt)
                ?? throw new AppException(404, "Task assignment not found.");

            var volunteer = await _volunteers.GetByIdAsync(assignment.VolunteerId, innerCt)
                ?? throw new AppException(404, "Volunteer not found.");

            EnsureOwnerOrCoordinator(actor, volunteer);

            if (assignment.Status != AssignmentStatus.Accepted)
                throw new AppException(409, $"Only accepted assignments can be completed (current: {assignment.Status}).");

            var now = DateTime.UtcNow;
            assignment.Status = AssignmentStatus.Completed;
            assignment.CompletedAtUtc = now;
            assignment.HoursWorked = req.HoursWorked;

            var task = await _volunteers.GetTaskByIdAsync(assignment.VolunteerTaskId, innerCt);
            if (task is not null)
            {
                var taskAssignments = await _volunteers.GetAssignmentsForTaskAsync(task.Id, innerCt);
                if (taskAssignments.All(a => a.Id == assignment.Id || a.Status is AssignmentStatus.Completed or AssignmentStatus.Declined))
                    task.Status = VolunteerTaskStatus.Completed;
            }

            // Free volunteer if they have no other accepted active tasks
            var allAssignments = await _volunteers.GetAllAssignmentsAsync(innerCt);
            var hasOtherActive = allAssignments.Any(a =>
                a.VolunteerId == volunteer.Id &&
                a.Id != assignment.Id &&
                a.Status == AssignmentStatus.Accepted);
            // An offline volunteer stays offline after finishing work they had already accepted.
            if (!hasOtherActive &&
                volunteer.VerificationStatus == VerificationStatus.Verified &&
                volunteer.Status != VolunteerStatus.Unavailable)
                volunteer.Status = VolunteerStatus.Available;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "TASK_ASSIGNMENT_COMPLETED", "TaskAssignment", assignment.Id.ToString(),
                $"Completed assignment with {req.HoursWorked} hours worked.",
                originalValue: AssignmentStatus.Accepted.ToString(),
                newValue: AssignmentStatus.Completed.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new VolunteerTaskAssignedEvent(assignment.VolunteerTaskId, assignment.Id, volunteer.Id, AssignmentStatus.Completed, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            var volUser = await _users.GetByIdAsync(volunteer.UserId, innerCt);
            return MapAssignmentDto(assignment, volUser?.FullName ?? "Volunteer");
        }, ct);
    }

    public async Task<VolunteerMatchResponseDto> MatchAsync(
        Guid actorId,
        Guid taskId,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        var task = await _volunteers.GetTaskByIdAsync(taskId, ct)
            ?? throw new AppException(404, "Volunteer task not found.");

        var targetLanguage = "en";
        if (task.RequestId.HasValue)
        {
            var req = await _contextRepo.GetRequestByIdAsync(task.RequestId.Value, ct);
            if (req is not null && !string.IsNullOrWhiteSpace(req.Language))
                targetLanguage = req.Language;
        }

        var volunteers = await _volunteers.ListAsync(ct);
        var users = (await _users.ListAsync(ct)).ToDictionary(u => u.Id, u => u.FullName);
        var skills = (await _volunteers.GetAllVolunteerSkillsAsync(ct))
            .GroupBy(s => s.VolunteerId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<VolunteerSkill>)g.ToList());
        var avails = (await _volunteers.GetAllAvailabilitiesAsync(ct))
            .GroupBy(a => a.VolunteerId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<VolunteerAvailability>)g.ToList());

        var distances = new Dictionary<Guid, decimal>();
        if (task.Latitude.HasValue && task.Longitude.HasValue)
        {
            foreach (var v in volunteers.Where(x => x.VerificationStatus == VerificationStatus.Verified && x.HomeLatitude.HasValue && x.HomeLongitude.HasValue))
            {
                decimal km;
                try
                {
                    var route = await _mapService.GetRouteAsync(
                        v.HomeLatitude!.Value, v.HomeLongitude!.Value, task.Latitude.Value, task.Longitude.Value, ct);
                    km = route.DistanceKm;
                }
                catch
                {
                    km = GeoDistance.CalculateKm(
                        v.HomeLatitude!.Value, v.HomeLongitude!.Value, task.Latitude.Value, task.Longitude.Value);
                }
                distances[v.Id] = km;
            }
        }

        var ranked = _matchingStrategy.RankVolunteers(new VolunteerMatchingContext(
            task, targetLanguage, volunteers, users, skills, avails, distances));

        var top = ranked.FirstOrDefault();
        var now = DateTime.UtcNow;

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var rec = new AiRecommendation
            {
                Type = AiRecommendationType.VolunteerMatch,
                TargetEntityType = "VolunteerTask",
                TargetEntityId = task.Id,
                RequestId = task.RequestId,
                ModelName = "ReliefHub-VolunteerMatchingStrategy",
                ModelVersion = "v1.0",
                InputSummary = $"Task '{task.Title}', requiredSkill={task.RequiredSkillId}, lang={targetLanguage}",
                OutputJson = JsonSerializer.Serialize(ranked, JsonOptions),
                SuggestedValue = top?.VolunteerId.ToString() ?? string.Empty,
                ConfidenceScore = top is null ? 0m : Math.Round(Math.Min(1m, top.SkillMatch / 100m), 4),
                Rationale = top is null
                    ? "No verified volunteers matched."
                    : $"Top match: {top.VolunteerName} (score {top.SkillMatch}, distance {top.Distance}km).",
                IsFallbackRule = true,
                Status = RecommendationStatus.Pending,
                CreatedAtUtc = now
            };

            await _recommendations.AddAsync(rec, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_MATCH_RECOMMENDED", "AiRecommendation", rec.Id.ToString(),
                $"Generated volunteer match recommendation for task '{task.Title}' ({ranked.Count} candidates).",
                newValue: rec.SuggestedValue,
                isAiRelated: true,
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new Events.AiRecommendationCreatedEvent(rec.Id, rec.Type, rec.RequestId, rec.TargetEntityId, rec.ConfidenceScore, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new VolunteerMatchResponseDto(rec.Id, rec.Status, task.Id, ranked);
        }, ct);
    }

    public async Task<TaskAssignmentDto> ApproveMatchAsync(
        Guid actorId,
        Guid recommendationId,
        ApproveVolunteerMatchRequest? req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var rec = await _recommendations.GetByIdAsync(recommendationId, innerCt)
                ?? throw new AppException(404, "AI recommendation not found.");

            if (rec.Type != AiRecommendationType.VolunteerMatch)
                throw new AppException(422, "Recommendation is not a volunteer match.");

            if (rec.Status != RecommendationStatus.Pending)
                throw new AppException(409, $"Recommendation has already been processed ({rec.Status}).");

            var volunteerId = req?.VolunteerId
                ?? (Guid.TryParse(rec.SuggestedValue, out var parsed) ? parsed : throw new AppException(422, "No volunteer selected."));

            var volunteer = await _volunteers.GetByIdAsync(volunteerId, innerCt)
                ?? throw new AppException(404, "Volunteer not found.");

            if (volunteer.VerificationStatus != VerificationStatus.Verified)
                throw new AppException(422, "Only verified volunteers can be assigned.");

            if (volunteer.Status == VolunteerStatus.Unavailable)
                throw new AppException(422, OfflineVolunteerMessage);

            var task = await _volunteers.GetTaskByIdAsync(rec.TargetEntityId, innerCt)
                ?? throw new AppException(404, "Target volunteer task not found.");

            var existing = await _volunteers.GetAssignmentAsync(task.Id, volunteer.Id, innerCt);
            if (existing is not null)
                throw new AppException(409, "Volunteer already assigned to this task.");

            var now = DateTime.UtcNow;
            rec.Status = req?.VolunteerId.HasValue == true && req.VolunteerId != Guid.Parse(rec.SuggestedValue)
                ? RecommendationStatus.Modified
                : RecommendationStatus.Approved;

            var assignment = new TaskAssignment
            {
                VolunteerTaskId = task.Id,
                VolunteerId = volunteer.Id,
                Status = AssignmentStatus.Offered,
                AiRecommendationId = rec.Id,
                MatchScore = rec.ConfidenceScore,
                OfferedAtUtc = now
            };
            await _volunteers.AddAssignmentAsync(assignment, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_MATCH_APPROVED", "AiRecommendation", rec.Id.ToString(),
                $"Approved volunteer match assigning {volunteer.Id} to task {task.Id}.",
                originalValue: RecommendationStatus.Pending.ToString(),
                newValue: rec.Status.ToString(),
                isAiRelated: true,
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new VolunteerTaskAssignedEvent(task.Id, assignment.Id, volunteer.Id, AssignmentStatus.Offered, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            var volUser = await _users.GetByIdAsync(volunteer.UserId, innerCt);
            return MapAssignmentDto(assignment, volUser?.FullName ?? "Volunteer");
        }, ct);
    }

    public async Task<MobilizationCommunicationDto> MobilizeAsync(
        Guid actorId,
        MobilizeVolunteersRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.VolunteerCoordinator, UserRole.EmergencyCoordinator);

        var volunteers = await _volunteers.ListAsync(ct);
        var skills = await _volunteers.ListSkillsAsync(ct);
        var vSkills = await _volunteers.GetAllVolunteerSkillsAsync(ct);

        var eligible = volunteers.Where(v =>
            v.VerificationStatus == VerificationStatus.Verified &&
            v.Status != VolunteerStatus.Unavailable);

        if (req.CrisisEventId.HasValue)
            eligible = eligible.Where(v => v.CrisisEventId == req.CrisisEventId.Value);

        if (!string.IsNullOrWhiteSpace(req.Skill))
        {
            var matchingSkillIds = skills
                .Where(s => s.Name.Contains(req.Skill.Trim(), StringComparison.OrdinalIgnoreCase))
                .Select(s => s.Id)
                .ToHashSet();

            var matchingVolIds = vSkills
                .Where(vs => matchingSkillIds.Contains(vs.SkillId))
                .Select(vs => vs.VolunteerId)
                .ToHashSet();

            eligible = eligible.Where(v => matchingVolIds.Contains(v.Id));
        }

        var recipientCount = eligible.Count();

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var now = DateTime.UtcNow;
            var primaryChannel = req.Channels.First();
            CommunicationBatch? primaryBatch = null;

            foreach (var channel in req.Channels.Distinct())
            {
                var batch = new CommunicationBatch
                {
                    Type = channel,
                    Subject = string.IsNullOrWhiteSpace(req.Subject) ? "Emergency Volunteer Mobilization" : req.Subject.Trim(),
                    Body = req.Message.Trim(),
                    RecipientCount = recipientCount,
                    DeliveredCount = recipientCount,
                    FailedCount = 0,
                    IsDuplicateSuppressed = false,
                    Language = req.Language,
                    Status = CommunicationStatus.Sent,
                    CrisisEventId = req.CrisisEventId,
                    SentAtUtc = now,
                    CreatedAtUtc = now
                };

                await _contextRepo.AddCommunicationBatchAsync(batch, innerCt);
                if (channel == primaryChannel)
                    primaryBatch = batch;

                await _events.PublishAsync(
                    new VolunteerMobilizedEvent(batch.Id, channel, recipientCount, req.CrisisEventId, now),
                    innerCt);
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEERS_MOBILIZED", "CommunicationBatch", primaryBatch!.Id.ToString(),
                $"Mobilized {recipientCount} volunteers via {string.Join(',', req.Channels)}.",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new MobilizationCommunicationDto(
                primaryBatch.Id,
                primaryBatch.Type,
                primaryBatch.Subject,
                primaryBatch.Body,
                primaryBatch.RecipientCount,
                primaryBatch.SentAtUtc ?? now,
                primaryBatch.Status,
                primaryBatch.DeliveredCount,
                primaryBatch.FailedCount,
                primaryBatch.IsDuplicateSuppressed,
                primaryBatch.Language,
                primaryBatch.CrisisEventId);
        }, ct);
    }

    private async Task<TaskAssignmentDto> RespondToAssignmentAsync(
        Guid actorId,
        Guid assignmentId,
        bool accept,
        string? ip,
        CancellationToken ct)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var assignment = await _volunteers.GetAssignmentByIdAsync(assignmentId, innerCt)
                ?? throw new AppException(404, "Task assignment not found.");

            var volunteer = await _volunteers.GetByIdAsync(assignment.VolunteerId, innerCt)
                ?? throw new AppException(404, "Volunteer not found.");

            EnsureOwnerOrCoordinator(actor, volunteer);

            if (assignment.Status != AssignmentStatus.Offered)
                throw new AppException(409, $"Assignment in status '{assignment.Status}' cannot be modified.");

            if (accept && volunteer.Status == VolunteerStatus.Unavailable)
                throw new AppException(422, "You are currently offline. Go online to accept new volunteer assignments.");

            var now = DateTime.UtcNow;
            assignment.Status = accept ? AssignmentStatus.Accepted : AssignmentStatus.Declined;
            assignment.RespondedAtUtc = now;

            if (accept)
            {
                volunteer.Status = VolunteerStatus.OnTask;
                var task = await _volunteers.GetTaskByIdAsync(assignment.VolunteerTaskId, innerCt);
                if (task is not null && task.Status == VolunteerTaskStatus.Assigned)
                    task.Status = VolunteerTaskStatus.Accepted;
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                accept ? "TASK_ASSIGNMENT_ACCEPTED" : "TASK_ASSIGNMENT_DECLINED",
                "TaskAssignment", assignment.Id.ToString(),
                $"Volunteer {volunteer.Id} {(accept ? "accepted" : "declined")} task {assignment.VolunteerTaskId}.",
                originalValue: AssignmentStatus.Offered.ToString(),
                newValue: assignment.Status.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new VolunteerTaskAssignedEvent(assignment.VolunteerTaskId, assignment.Id, volunteer.Id, assignment.Status, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            var volUser = await _users.GetByIdAsync(volunteer.UserId, innerCt);
            return MapAssignmentDto(assignment, volUser?.FullName ?? "Volunteer");
        }, ct);
    }

    private async Task<VolunteerTaskDto> CreateTaskInternalAsync(
        User actor,
        CreateVolunteerTaskRequest req,
        Guid? assignVolunteerId,
        string? ip,
        CancellationToken ct)
    {
        var starts = req.StartsAtUtc ?? DateTime.UtcNow;
        var ends = req.EndsAtUtc ?? starts.AddHours(4);
        if (ends <= starts)
            throw new AppException(422, "EndsAtUtc must be after StartsAtUtc.");

        var crisisId = req.CrisisEventId;
        if (!crisisId.HasValue)
        {
            var activeCrisis = await _contextRepo.GetFirstActiveCrisisAsync(ct)
                ?? throw new AppException(422, "CrisisEventId is required when no active crisis event exists.");
            crisisId = activeCrisis.Id;
        }
        else if (await _contextRepo.GetCrisisByIdAsync(crisisId.Value, ct) is null)
        {
            throw new AppException(404, "Crisis event not found.");
        }

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            Guid? skillId = req.RequiredSkillId;
            if (!skillId.HasValue && !string.IsNullOrWhiteSpace(req.RequiredSkillName))
                skillId = (await EnsureSkillAsync(req.RequiredSkillName, innerCt)).Id;

            var now = DateTime.UtcNow;
            var task = new VolunteerTask
            {
                CrisisEventId = crisisId.Value,
                OperationalAreaId = req.OperationalAreaId,
                RequestId = req.RequestId,
                Title = req.Title.Trim(),
                Description = req.Description.Trim(),
                RequiredSkillId = skillId,
                VolunteersNeeded = req.VolunteersNeeded,
                Latitude = req.Location.Lat,
                Longitude = req.Location.Lng,
                AddressText = string.IsNullOrWhiteSpace(req.Location.Address) ? null : req.Location.Address.Trim(),
                District = string.IsNullOrWhiteSpace(req.Location.District) ? null : req.Location.District.Trim(),
                Province = string.IsNullOrWhiteSpace(req.Location.Province) ? null : req.Location.Province.Trim(),
                StartsAtUtc = starts,
                EndsAtUtc = ends,
                Status = VolunteerTaskStatus.Assigned,
                CreatedByUserId = actor.Id,
                CreatedAtUtc = now
            };
            await _volunteers.AddTaskAsync(task, innerCt);

            if (assignVolunteerId.HasValue)
            {
                var assignment = new TaskAssignment
                {
                    VolunteerTaskId = task.Id,
                    VolunteerId = assignVolunteerId.Value,
                    Status = AssignmentStatus.Offered,
                    OfferedAtUtc = now
                };
                await _volunteers.AddAssignmentAsync(assignment, innerCt);

                await _events.PublishAsync(
                    new VolunteerTaskAssignedEvent(task.Id, assignment.Id, assignVolunteerId.Value, AssignmentStatus.Offered, now),
                    innerCt);
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_TASK_CREATED", "VolunteerTask", task.Id.ToString(),
                $"Created volunteer task '{task.Title}'.",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await MapSingleTaskDtoAsync(task, innerCt);
        }, ct);
    }

    private async Task<List<VolunteerSkill>> ResolveVolunteerSkillsAsync(
        Guid volunteerId,
        List<VolunteerSkillInput> inputs,
        CancellationToken ct)
    {
        var result = new List<VolunteerSkill>();
        var seenSkillIds = new HashSet<Guid>();
        foreach (var item in inputs)
        {
            var skill = await EnsureSkillAsync(item.Name, ct, item.Category);
            if (seenSkillIds.Add(skill.Id))
            {
                result.Add(new VolunteerSkill
                {
                    VolunteerId = volunteerId,
                    SkillId = skill.Id,
                    Level = item.Level
                });
            }
        }
        return result;
    }

    private async Task<Skill> EnsureSkillAsync(string name, CancellationToken ct, string? category = null)
    {
        var trimmed = name.Trim();
        var existing = await _volunteers.GetSkillByNameAsync(trimmed, ct);
        if (existing is not null) return existing;

        var created = new Skill
        {
            Name = trimmed,
            Category = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim()
        };
        await _volunteers.AddSkillAsync(created, ct);
        return created;
    }

    private static List<VolunteerAvailability> ParseAvailabilitySlots(List<VolunteerAvailabilityDto> inputs)
    {
        var slots = new List<VolunteerAvailability>(inputs.Count);
        foreach (var item in inputs)
        {
            if (!TimeOnly.TryParseExact(item.StartTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                !TimeOnly.TryParseExact(item.EndTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
            {
                throw new AppException(422, $"Invalid time format '{item.StartTime}'-'{item.EndTime}'. Expected HH:mm.");
            }
            if (end <= start)
                throw new AppException(422, $"Availability EndTime ({item.EndTime}) must be after StartTime ({item.StartTime}).");

            slots.Add(new VolunteerAvailability
            {
                DayOfWeek = (DayOfWeek)item.DayOfWeek,
                StartTime = start,
                EndTime = end
            });
        }
        return slots;
    }

    private static void EnsureOwnerOrCoordinator(User actor, Volunteer volunteer)
    {
        if (volunteer.UserId != actor.Id &&
            actor.Role is not (UserRole.VolunteerCoordinator or UserRole.EmergencyCoordinator))
        {
            throw new AppException(403, "Only the volunteer or a volunteer coordinator can perform this action.");
        }
    }

    private async Task<VolunteerDto> LoadSingleVolunteerDtoAsync(Volunteer v, CancellationToken ct)
    {
        var users = (await _users.ListAsync(ct)).ToDictionary(u => u.Id);
        var skillsById = (await _volunteers.ListSkillsAsync(ct)).ToDictionary(s => s.Id);
        var vSkills = new Dictionary<Guid, IReadOnlyList<VolunteerSkill>>
        {
            [v.Id] = await _volunteers.GetVolunteerSkillsAsync(v.Id, ct)
        };
        var avails = new Dictionary<Guid, IReadOnlyList<VolunteerAvailability>>
        {
            [v.Id] = await _volunteers.GetAvailabilitiesAsync(v.Id, ct)
        };
        var assignments = (await _volunteers.GetAllAssignmentsAsync(ct))
            .Where(a => a.VolunteerId == v.Id)
            .GroupBy(a => a.VolunteerId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<TaskAssignment>)g.ToList());

        return BuildVolunteerDto(v, users, skillsById, vSkills, avails, assignments);
    }

    private static VolunteerDto BuildVolunteerDto(
        Volunteer v,
        IReadOnlyDictionary<Guid, User> users,
        IReadOnlyDictionary<Guid, Skill> skillsById,
        IReadOnlyDictionary<Guid, IReadOnlyList<VolunteerSkill>> vSkills,
        IReadOnlyDictionary<Guid, IReadOnlyList<VolunteerAvailability>> avails,
        IReadOnlyDictionary<Guid, IReadOnlyList<TaskAssignment>> assignments)
    {
        users.TryGetValue(v.UserId, out var user);
        var skillNames = vSkills.TryGetValue(v.Id, out var vsList)
            ? vsList.Select(vs => skillsById.TryGetValue(vs.SkillId, out var s) ? s.Name : "Skill").ToList()
            : new List<string>();

        var availDtos = avails.TryGetValue(v.Id, out var avList)
            ? avList.Select(a => new VolunteerAvailabilityDto(
                (int)a.DayOfWeek,
                a.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                a.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture))).ToList()
            : new List<VolunteerAvailabilityDto>();

        var vAssignments = assignments.TryGetValue(v.Id, out var aList)
            ? aList
            : Array.Empty<TaskAssignment>();

        var currentTaskId = vAssignments
            .FirstOrDefault(a => a.Status is AssignmentStatus.Accepted or AssignmentStatus.Offered)?.VolunteerTaskId;
        var completedCount = vAssignments.Count(a => a.Status == AssignmentStatus.Completed);
        var rating = v.VerificationStatus == VerificationStatus.Verified
            ? Math.Round(4.5m + Math.Min(0.5m, completedCount * 0.05m), 1)
            : 0m;

        var languages = v.Languages
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        return new VolunteerDto(
            Id: v.Id,
            UserId: v.UserId,
            Name: user?.FullName ?? "Volunteer",
            Email: user?.Email ?? string.Empty,
            Phone: v.Phone ?? user?.Phone ?? string.Empty,
            Location: new GeoLocationDto(v.HomeLatitude ?? 6.9271m, v.HomeLongitude ?? 79.8612m, v.AddressText, v.District, v.Province),
            Skills: skillNames,
            Availability: availDtos,
            Status: v.Status,
            VerificationStatus: v.VerificationStatus,
            CurrentTaskId: currentTaskId,
            CompletedTasks: completedCount,
            Rating: rating,
            CrisisEventId: v.CrisisEventId,
            MaxTravelKm: v.MaxTravelKm,
            Languages: languages);
    }

    private async Task<PagedResult<VolunteerTaskDto>> FilterAndMapTasksAsync(
        IReadOnlyList<VolunteerTask> tasks,
        VolunteerTaskFilterQuery query,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        IEnumerable<VolunteerTask> filtered = tasks;

        if (query.CrisisEventId.HasValue)
            filtered = filtered.Where(t => t.CrisisEventId == query.CrisisEventId.Value);

        if (query.Status.HasValue)
            filtered = filtered.Where(t => t.Status == query.Status.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(t =>
                t.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.Description.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToList();
        var desc = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<VolunteerTask> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "title" => desc ? list.OrderByDescending(t => t.Title) : list.OrderBy(t => t.Title),
            "startsat" => desc ? list.OrderByDescending(t => t.StartsAtUtc) : list.OrderBy(t => t.StartsAtUtc),
            _ => desc ? list.OrderByDescending(t => t.CreatedAtUtc) : list.OrderBy(t => t.CreatedAtUtc)
        };

        var skills = (await _volunteers.ListSkillsAsync(ct)).ToDictionary(s => s.Id);
        var volunteers = (await _volunteers.ListAsync(ct)).ToDictionary(v => v.Id);
        var users = (await _users.ListAsync(ct)).ToDictionary(u => u.Id);
        var assignments = (await _volunteers.GetAllAssignmentsAsync(ct))
            .GroupBy(a => a.VolunteerTaskId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.OfferedAtUtc).FirstOrDefault());

        var items = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => MapTaskDto(t, skills, volunteers, users, assignments))
            .ToList();

        return new PagedResult<VolunteerTaskDto>(items, list.Count, page, pageSize);
    }

    private async Task<VolunteerTaskDto> MapSingleTaskDtoAsync(VolunteerTask task, CancellationToken ct)
    {
        var skills = (await _volunteers.ListSkillsAsync(ct)).ToDictionary(s => s.Id);
        var volunteers = (await _volunteers.ListAsync(ct)).ToDictionary(v => v.Id);
        var users = (await _users.ListAsync(ct)).ToDictionary(u => u.Id);
        var taskAssignments = await _volunteers.GetAssignmentsForTaskAsync(task.Id, ct);
        var primary = taskAssignments.OrderByDescending(x => x.OfferedAtUtc).FirstOrDefault();
        var map = primary is null
            ? new Dictionary<Guid, TaskAssignment?>()
            : new Dictionary<Guid, TaskAssignment?> { [task.Id] = primary };

        return MapTaskDto(task, skills, volunteers, users, map);
    }

    private static VolunteerTaskDto MapTaskDto(
        VolunteerTask t,
        IReadOnlyDictionary<Guid, Skill> skills,
        IReadOnlyDictionary<Guid, Volunteer> volunteers,
        IReadOnlyDictionary<Guid, User> users,
        IReadOnlyDictionary<Guid, TaskAssignment?> primaryAssignmentByTask)
    {
        primaryAssignmentByTask.TryGetValue(t.Id, out var assignment);
        string volunteerName = string.Empty;
        if (assignment is not null &&
            volunteers.TryGetValue(assignment.VolunteerId, out var v) &&
            users.TryGetValue(v.UserId, out var u))
        {
            volunteerName = u.FullName;
        }

        string? reqSkill = t.RequiredSkillId.HasValue && skills.TryGetValue(t.RequiredSkillId.Value, out var sk)
            ? sk.Name
            : null;

        return new VolunteerTaskDto(
            Id: t.Id,
            VolunteerId: assignment?.VolunteerId,
            VolunteerName: volunteerName,
            RequestId: t.RequestId,
            Title: t.Title,
            Description: t.Description,
            Location: new GeoLocationDto(t.Latitude ?? 6.9271m, t.Longitude ?? 79.8612m, t.AddressText, t.District, t.Province),
            Status: t.Status,
            AssignedAt: assignment?.OfferedAtUtc ?? t.CreatedAtUtc,
            AcceptedAt: assignment?.RespondedAtUtc,
            CompletedAt: assignment?.CompletedAtUtc,
            RequiredSkill: reqSkill,
            VolunteersNeeded: t.VolunteersNeeded,
            StartsAtUtc: t.StartsAtUtc,
            EndsAtUtc: t.EndsAtUtc,
            CrisisEventId: t.CrisisEventId);
    }

    private static TaskAssignmentDto MapAssignmentDto(TaskAssignment a, string volunteerName) => new(
        a.Id, a.VolunteerTaskId, a.VolunteerId, volunteerName, a.Status,
        a.AiRecommendationId, a.MatchScore, a.OfferedAtUtc, a.RespondedAtUtc, a.CompletedAtUtc, a.HoursWorked);
}
