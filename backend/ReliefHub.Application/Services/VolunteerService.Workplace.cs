using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.DTOs.Volunteers;
using ReliefHub.Application.Events;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

/// <summary>
/// Volunteer Workplace features for the signed-in volunteer: Go Online / Go Offline, browsing open
/// opportunities (review before accepting, never auto-assigned) and listing their own assignments.
/// Built on the existing Volunteer, VolunteerTask and TaskAssignment entities — no schema changes.
/// </summary>
public partial class VolunteerService
{
    private const string RestrictionOffline = "offline";
    private const string RestrictionPending = "pending_verification";
    private const string RestrictionRejected = "rejected";

    public async Task<VolunteerOnlineStatusDto> GetMyOnlineStatusAsync(Guid actorId, CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await RequireOwnVolunteerAsync(actorId, ct);
        var mine = await GetOwnAssignmentsAsync(volunteer.Id, ct);
        return BuildOnlineStatus(volunteer, mine);
    }

    public async Task<VolunteerOnlineStatusDto> SetMyOnlineStatusAsync(
        Guid actorId,
        UpdateVolunteerOnlineStatusRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var goOnline = req.Online ?? throw new AppException(400, "Online is required.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var volunteer = await RequireOwnVolunteerAsync(actorId, innerCt);
            var mine = await GetOwnAssignmentsAsync(volunteer.Id, innerCt);
            var prev = volunteer.Status;

            if (goOnline)
            {
                if (volunteer.VerificationStatus == VerificationStatus.Pending)
                    throw new AppException(422, "Your volunteer profile is awaiting verification. You can go online once a coordinator verifies it.");
                if (volunteer.VerificationStatus == VerificationStatus.Rejected)
                    throw new AppException(422, "Your volunteer application was not approved, so you can't go online. Contact a volunteer coordinator for help.");

                var hasActive = mine.Any(a => a.Status == AssignmentStatus.Accepted);
                volunteer.Status = hasActive ? VolunteerStatus.OnTask : VolunteerStatus.Available;
            }
            else
            {
                // Going offline never cancels or changes accepted assignments — it only stops new matching/invitations.
                volunteer.Status = VolunteerStatus.Unavailable;
            }

            if (prev != volunteer.Status)
            {
                await _audit.RecordAsync(
                    actor.Id, actor.FullName, actor.Role.ToString(),
                    "VOLUNTEER_AVAILABILITY_CHANGED", "Volunteer", volunteer.Id.ToString(),
                    goOnline ? "Volunteer went online." : "Volunteer went offline.",
                    originalValue: prev.ToString(),
                    newValue: volunteer.Status.ToString(),
                    ip: ip, ct: innerCt);

                await _uow.SaveChangesAsync(innerCt);
            }

            return BuildOnlineStatus(volunteer, mine);
        }, ct);
    }

    public async Task<VolunteerOpportunitiesDto> ListMyOpportunitiesAsync(Guid actorId, CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await RequireOwnVolunteerAsync(actorId, ct);

        var now = DateTime.UtcNow;
        var tasks = await _volunteers.ListTasksAsync(ct);
        var allAssignments = await _volunteers.GetAllAssignmentsAsync(ct);
        var byTask = allAssignments
            .GroupBy(a => a.VolunteerTaskId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var skillsById = (await _volunteers.ListSkillsAsync(ct)).ToDictionary(s => s.Id);
        var mySkillIds = (await _volunteers.GetVolunteerSkillsAsync(volunteer.Id, ct))
            .Select(s => s.SkillId)
            .ToHashSet();

        var candidates = tasks
            .Where(t => t.Status is not (VolunteerTaskStatus.Completed or VolunteerTaskStatus.Cancelled))
            .Where(t => t.EndsAtUtc > now)
            .Where(t => !byTask.TryGetValue(t.Id, out var list) || list.All(a => a.VolunteerId != volunteer.Id))
            .Select(t => (Task: t, Spots: SpotsRemaining(t, byTask)))
            .Where(x => x.Spots > 0)
            .ToList();

        var crises = await LoadCrisesAsync(candidates.Select(c => c.Task.CrisisEventId), ct);

        var items = candidates
            .Where(c => !crises.TryGetValue(c.Task.CrisisEventId, out var crisis) || crisis is null || crisis.Status != CrisisStatus.Closed)
            .Select(c =>
            {
                var t = c.Task;
                decimal? distance = volunteer.HomeLatitude.HasValue && volunteer.HomeLongitude.HasValue &&
                                    t.Latitude.HasValue && t.Longitude.HasValue
                    ? Math.Round(GeoDistance.CalculateKm(
                        volunteer.HomeLatitude.Value, volunteer.HomeLongitude.Value, t.Latitude.Value, t.Longitude.Value), 1)
                    : null;
                string? skill = t.RequiredSkillId.HasValue && skillsById.TryGetValue(t.RequiredSkillId.Value, out var s)
                    ? s.Name
                    : null;
                crises.TryGetValue(t.CrisisEventId, out var crisisEvent);

                return new VolunteerOpportunityDto(
                    TaskId: t.Id,
                    Title: t.Title,
                    Description: t.Description,
                    Location: new GeoLocationDto(t.Latitude ?? 6.9271m, t.Longitude ?? 79.8612m, t.AddressText, t.District, t.Province),
                    Status: t.Status,
                    RequiredSkill: skill,
                    SkillMatch: !t.RequiredSkillId.HasValue || mySkillIds.Contains(t.RequiredSkillId.Value),
                    VolunteersNeeded: t.VolunteersNeeded,
                    SpotsRemaining: c.Spots,
                    StartsAtUtc: t.StartsAtUtc,
                    EndsAtUtc: t.EndsAtUtc,
                    CrisisEventId: t.CrisisEventId,
                    CrisisName: crisisEvent?.Name,
                    DistanceKm: distance,
                    WithinTravelRange: distance is null || distance <= volunteer.MaxTravelKm,
                    PostedAtUtc: t.CreatedAtUtc);
            })
            .OrderByDescending(o => o.SkillMatch)
            .ThenByDescending(o => o.WithinTravelRange)
            .ThenBy(o => o.StartsAtUtc)
            .ToList();

        var restriction = AcceptRestriction(volunteer);
        return new VolunteerOpportunitiesDto(restriction is null, restriction, items);
    }

    public async Task<MyVolunteerAssignmentDto> AcceptOpportunityAsync(
        Guid actorId,
        Guid taskId,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var volunteer = await RequireOwnVolunteerAsync(actorId, innerCt);
            EnsureCanAccept(volunteer);

            var task = await RequireOpenTaskAsync(taskId, innerCt);
            await EnsureNoExistingAssignmentAsync(task.Id, volunteer.Id, innerCt);

            var taskAssignments = await _volunteers.GetAssignmentsForTaskAsync(task.Id, innerCt);
            var filled = taskAssignments.Count(a => a.Status is AssignmentStatus.Accepted or AssignmentStatus.Completed);
            if (filled >= Math.Max(1, task.VolunteersNeeded))
                throw new AppException(409, "This opportunity already has all the volunteers it needs.");

            var now = DateTime.UtcNow;
            var assignment = new TaskAssignment
            {
                VolunteerTaskId = task.Id,
                VolunteerId = volunteer.Id,
                Status = AssignmentStatus.Accepted,
                OfferedAtUtc = now,
                RespondedAtUtc = now
            };
            await _volunteers.AddAssignmentAsync(assignment, innerCt);

            volunteer.Status = VolunteerStatus.OnTask;
            if (task.Status == VolunteerTaskStatus.Assigned)
                task.Status = VolunteerTaskStatus.Accepted;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_OPPORTUNITY_ACCEPTED", "TaskAssignment", assignment.Id.ToString(),
                $"Volunteer {volunteer.Id} signed up for task '{task.Title}'.",
                newValue: AssignmentStatus.Accepted.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new VolunteerTaskAssignedEvent(task.Id, assignment.Id, volunteer.Id, AssignmentStatus.Accepted, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            var crises = await LoadCrisesAsync(new[] { task.CrisisEventId }, innerCt);
            var skills = (await _volunteers.ListSkillsAsync(innerCt)).ToDictionary(s => s.Id);
            return MapMyAssignment(assignment, task, skills, crises);
        }, ct);
    }

    public async Task DeclineOpportunityAsync(Guid actorId, Guid taskId, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var volunteer = await RequireOwnVolunteerAsync(actorId, innerCt);
            var task = await _volunteers.GetTaskByIdAsync(taskId, innerCt)
                ?? throw new AppException(404, "Volunteer task not found.");
            await EnsureNoExistingAssignmentAsync(task.Id, volunteer.Id, innerCt);

            // Recorded as a Declined assignment so the opportunity stops being shown to this volunteer.
            var now = DateTime.UtcNow;
            var assignment = new TaskAssignment
            {
                VolunteerTaskId = task.Id,
                VolunteerId = volunteer.Id,
                Status = AssignmentStatus.Declined,
                OfferedAtUtc = now,
                RespondedAtUtc = now
            };
            await _volunteers.AddAssignmentAsync(assignment, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "VOLUNTEER_OPPORTUNITY_DECLINED", "TaskAssignment", assignment.Id.ToString(),
                $"Volunteer {volunteer.Id} declined opportunity '{task.Title}'.",
                newValue: AssignmentStatus.Declined.ToString(),
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<IReadOnlyList<MyVolunteerAssignmentDto>> ListMyAssignmentsAsync(Guid actorId, CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);
        var volunteer = await RequireOwnVolunteerAsync(actorId, ct);

        var mine = await GetOwnAssignmentsAsync(volunteer.Id, ct);
        var tasks = (await _volunteers.ListTasksAsync(ct)).ToDictionary(t => t.Id);
        var skills = (await _volunteers.ListSkillsAsync(ct)).ToDictionary(s => s.Id);
        var withTask = mine.Where(a => tasks.ContainsKey(a.VolunteerTaskId)).ToList();
        var crises = await LoadCrisesAsync(withTask.Select(a => tasks[a.VolunteerTaskId].CrisisEventId), ct);

        return withTask
            .OrderByDescending(a => a.CompletedAtUtc ?? a.RespondedAtUtc ?? a.OfferedAtUtc)
            .Select(a => MapMyAssignment(a, tasks[a.VolunteerTaskId], skills, crises))
            .ToList();
    }

    // ─── helpers ────────────────────────────────────────────────────────────

    private async Task<Volunteer> RequireOwnVolunteerAsync(Guid userId, CancellationToken ct)
        => await _volunteers.GetByUserIdAsync(userId, ct)
           ?? throw new AppException(404, "Volunteer profile not found for current user.");

    private async Task<List<TaskAssignment>> GetOwnAssignmentsAsync(Guid volunteerId, CancellationToken ct)
        => (await _volunteers.GetAllAssignmentsAsync(ct)).Where(a => a.VolunteerId == volunteerId).ToList();

    private async Task<VolunteerTask> RequireOpenTaskAsync(Guid taskId, CancellationToken ct)
    {
        var task = await _volunteers.GetTaskByIdAsync(taskId, ct)
            ?? throw new AppException(404, "Volunteer task not found.");
        if (task.Status is VolunteerTaskStatus.Completed or VolunteerTaskStatus.Cancelled)
            throw new AppException(409, "This opportunity is no longer open.");
        if (task.EndsAtUtc <= DateTime.UtcNow)
            throw new AppException(409, "This opportunity has already ended.");
        return task;
    }

    private async Task EnsureNoExistingAssignmentAsync(Guid taskId, Guid volunteerId, CancellationToken ct)
    {
        var existing = await _volunteers.GetAssignmentAsync(taskId, volunteerId, ct);
        if (existing is null) return;
        throw existing.Status == AssignmentStatus.Offered
            ? new AppException(409, "You've already been invited to this task. Respond to it from your invitations.")
            : new AppException(409, "You've already responded to this opportunity.");
    }

    private static string? AcceptRestriction(Volunteer v) => v.VerificationStatus switch
    {
        VerificationStatus.Pending => RestrictionPending,
        VerificationStatus.Rejected => RestrictionRejected,
        _ => v.Status == VolunteerStatus.Unavailable ? RestrictionOffline : null
    };

    private static void EnsureCanAccept(Volunteer v)
    {
        switch (AcceptRestriction(v))
        {
            case RestrictionPending:
                throw new AppException(422, "Your volunteer profile is awaiting verification. You can accept opportunities once it's verified.");
            case RestrictionRejected:
                throw new AppException(422, "Your volunteer application was not approved, so you can't accept opportunities.");
            case RestrictionOffline:
                throw new AppException(422, "You are currently offline. Go online to accept new volunteer opportunities.");
        }
    }

    private static int SpotsRemaining(VolunteerTask t, IReadOnlyDictionary<Guid, List<TaskAssignment>> byTask)
    {
        var filled = byTask.TryGetValue(t.Id, out var list)
            ? list.Count(a => a.Status is AssignmentStatus.Accepted or AssignmentStatus.Completed)
            : 0;
        return Math.Max(0, Math.Max(1, t.VolunteersNeeded) - filled);
    }

    private static VolunteerOnlineStatusDto BuildOnlineStatus(Volunteer v, IReadOnlyCollection<TaskAssignment> mine)
    {
        string? restriction = v.VerificationStatus switch
        {
            VerificationStatus.Pending => RestrictionPending,
            VerificationStatus.Rejected => RestrictionRejected,
            _ => null
        };

        return new VolunteerOnlineStatusDto(
            VolunteerId: v.Id,
            Online: v.Status != VolunteerStatus.Unavailable,
            Status: v.Status,
            VerificationStatus: v.VerificationStatus,
            CanGoOnline: restriction is null,
            Restriction: restriction,
            ActiveAssignments: mine.Count(a => a.Status == AssignmentStatus.Accepted),
            PendingInvitations: mine.Count(a => a.Status == AssignmentStatus.Offered));
    }

    private async Task<Dictionary<Guid, CrisisEvent?>> LoadCrisesAsync(IEnumerable<Guid> crisisIds, CancellationToken ct)
    {
        var map = new Dictionary<Guid, CrisisEvent?>();
        foreach (var id in crisisIds.Distinct())
            map[id] = await _contextRepo.GetCrisisByIdAsync(id, ct);
        return map;
    }

    private static MyVolunteerAssignmentDto MapMyAssignment(
        TaskAssignment a,
        VolunteerTask t,
        IReadOnlyDictionary<Guid, Skill> skills,
        IReadOnlyDictionary<Guid, CrisisEvent?> crises)
    {
        string? skill = t.RequiredSkillId.HasValue && skills.TryGetValue(t.RequiredSkillId.Value, out var s) ? s.Name : null;
        crises.TryGetValue(t.CrisisEventId, out var crisis);

        return new MyVolunteerAssignmentDto(
            Id: a.Id,
            Status: a.Status,
            OfferedAtUtc: a.OfferedAtUtc,
            RespondedAtUtc: a.RespondedAtUtc,
            CompletedAtUtc: a.CompletedAtUtc,
            HoursWorked: a.HoursWorked,
            TaskId: t.Id,
            Title: t.Title,
            Description: t.Description,
            Location: new GeoLocationDto(t.Latitude ?? 6.9271m, t.Longitude ?? 79.8612m, t.AddressText, t.District, t.Province),
            TaskStatus: t.Status,
            RequiredSkill: skill,
            StartsAtUtc: t.StartsAtUtc,
            EndsAtUtc: t.EndsAtUtc,
            CrisisEventId: t.CrisisEventId,
            CrisisName: crisis?.Name,
            RequestId: t.RequestId);
    }
}
