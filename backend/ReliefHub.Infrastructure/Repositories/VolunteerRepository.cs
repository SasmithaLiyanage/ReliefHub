using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Repositories;

/// <summary>Repository pattern: EF Core implementation of <see cref="IVolunteerRepository"/>.</summary>
public class VolunteerRepository : IVolunteerRepository
{
    private readonly AppDbContext _db;

    public VolunteerRepository(AppDbContext db) => _db = db;

    public Task<Volunteer?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Volunteers.FirstOrDefaultAsync(v => v.Id == id, ct);

    public Task<Volunteer?> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        => _db.Volunteers.FirstOrDefaultAsync(v => v.UserId == userId, ct);

    public async Task<IReadOnlyList<Volunteer>> ListAsync(CancellationToken ct = default)
        => await _db.Volunteers.AsNoTracking().OrderByDescending(v => v.CreatedAtUtc).ToListAsync(ct);

    public async Task AddAsync(Volunteer volunteer, CancellationToken ct = default)
        => await _db.Volunteers.AddAsync(volunteer, ct);

    public async Task<IReadOnlyList<Skill>> ListSkillsAsync(CancellationToken ct = default)
        => await _db.Skills.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);

    public Task<Skill?> GetSkillByIdAsync(Guid skillId, CancellationToken ct = default)
        => _db.Skills.FirstOrDefaultAsync(s => s.Id == skillId, ct);

    public Task<Skill?> GetSkillByNameAsync(string name, CancellationToken ct = default)
    {
        var normalized = name.Trim().ToLower();
        return _db.Skills.FirstOrDefaultAsync(s => s.Name.ToLower() == normalized, ct);
    }

    public async Task AddSkillAsync(Skill skill, CancellationToken ct = default)
        => await _db.Skills.AddAsync(skill, ct);

    public async Task<IReadOnlyList<VolunteerSkill>> GetVolunteerSkillsAsync(Guid volunteerId, CancellationToken ct = default)
        => await _db.VolunteerSkills.AsNoTracking().Where(vs => vs.VolunteerId == volunteerId).ToListAsync(ct);

    public async Task<IReadOnlyList<VolunteerSkill>> GetAllVolunteerSkillsAsync(CancellationToken ct = default)
        => await _db.VolunteerSkills.AsNoTracking().ToListAsync(ct);

    public async Task ReplaceVolunteerSkillsAsync(Guid volunteerId, IEnumerable<VolunteerSkill> skills, CancellationToken ct = default)
    {
        var existing = await _db.VolunteerSkills.Where(vs => vs.VolunteerId == volunteerId).ToListAsync(ct);
        _db.VolunteerSkills.RemoveRange(existing);
        await _db.VolunteerSkills.AddRangeAsync(skills, ct);
    }

    public async Task<IReadOnlyList<VolunteerAvailability>> GetAvailabilitiesAsync(Guid volunteerId, CancellationToken ct = default)
        => await _db.VolunteerAvailabilities.AsNoTracking().Where(a => a.VolunteerId == volunteerId).ToListAsync(ct);

    public async Task<IReadOnlyList<VolunteerAvailability>> GetAllAvailabilitiesAsync(CancellationToken ct = default)
        => await _db.VolunteerAvailabilities.AsNoTracking().ToListAsync(ct);

    public async Task ReplaceAvailabilitiesAsync(Guid volunteerId, IEnumerable<VolunteerAvailability> slots, CancellationToken ct = default)
    {
        var existing = await _db.VolunteerAvailabilities.Where(a => a.VolunteerId == volunteerId).ToListAsync(ct);
        _db.VolunteerAvailabilities.RemoveRange(existing);
        await _db.VolunteerAvailabilities.AddRangeAsync(slots, ct);
    }

    public Task<VolunteerTask?> GetTaskByIdAsync(Guid taskId, CancellationToken ct = default)
        => _db.VolunteerTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);

    public async Task<IReadOnlyList<VolunteerTask>> ListTasksAsync(CancellationToken ct = default)
        => await _db.VolunteerTasks.AsNoTracking().OrderByDescending(t => t.CreatedAtUtc).ToListAsync(ct);

    public async Task AddTaskAsync(VolunteerTask task, CancellationToken ct = default)
        => await _db.VolunteerTasks.AddAsync(task, ct);

    public void RemoveTask(VolunteerTask task) => _db.VolunteerTasks.Remove(task);

    public Task<TaskAssignment?> GetAssignmentByIdAsync(Guid assignmentId, CancellationToken ct = default)
        => _db.TaskAssignments.FirstOrDefaultAsync(a => a.Id == assignmentId, ct);

    public Task<TaskAssignment?> GetAssignmentAsync(Guid taskId, Guid volunteerId, CancellationToken ct = default)
        => _db.TaskAssignments.FirstOrDefaultAsync(a => a.VolunteerTaskId == taskId && a.VolunteerId == volunteerId, ct);

    public async Task<IReadOnlyList<TaskAssignment>> GetAssignmentsForTaskAsync(Guid taskId, CancellationToken ct = default)
        => await _db.TaskAssignments.Where(a => a.VolunteerTaskId == taskId).ToListAsync(ct);

    public async Task<IReadOnlyList<TaskAssignment>> GetAllAssignmentsAsync(CancellationToken ct = default)
        => await _db.TaskAssignments.AsNoTracking().ToListAsync(ct);

    public async Task AddAssignmentAsync(TaskAssignment assignment, CancellationToken ct = default)
        => await _db.TaskAssignments.AddAsync(assignment, ct);
}
