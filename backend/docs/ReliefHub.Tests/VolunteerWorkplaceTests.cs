using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Volunteers;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Application.Strategies;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using Xunit;

namespace ReliefHub.Tests;

/// <summary>Go Online / Go Offline, opportunities and "my assignments" for the Volunteer Workplace.</summary>
public class VolunteerWorkplaceTests
{
    private readonly Mock<IVolunteerRepository> _volunteers = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IModuleDContextRepository> _contextRepo = new();
    private readonly Mock<IAiRecommendationRepository> _recommendations = new();
    private readonly Mock<IMapService> _mapService = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IDomainEventPublisher> _events = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    private readonly User _coordinator = new()
    {
        Id = Guid.NewGuid(), Email = "coord@reliefhub.org", FullName = "Coordinator",
        Role = UserRole.VolunteerCoordinator, IsActive = true
    };

    private readonly User _citizen = new()
    {
        Id = Guid.NewGuid(), Email = "citizen@reliefhub.org", FullName = "Kavindi Perera",
        Role = UserRole.Citizen, IsActive = true
    };

    private readonly List<TaskAssignment> _assignments = new();

    private VolunteerService Sut(Volunteer vol, params VolunteerTask[] tasks)
    {
        _users.Setup(u => u.GetByIdAsync(_coordinator.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_coordinator);
        _users.Setup(u => u.GetByIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_citizen);
        _users.Setup(u => u.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<User> { _coordinator, _citizen });

        _volunteers.Setup(v => v.GetByUserIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(vol);
        _volunteers.Setup(v => v.GetByIdAsync(vol.Id, It.IsAny<CancellationToken>())).ReturnsAsync(vol);
        _volunteers.Setup(v => v.ListTasksAsync(It.IsAny<CancellationToken>())).ReturnsAsync(tasks);
        foreach (var t in tasks)
        {
            var task = t;
            _volunteers.Setup(v => v.GetTaskByIdAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);
            _volunteers.Setup(v => v.GetAssignmentsForTaskAsync(task.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => _assignments.Where(a => a.VolunteerTaskId == task.Id).ToList());
        }
        _volunteers.Setup(v => v.GetAllAssignmentsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => _assignments.ToList());
        _volunteers.Setup(v => v.GetAssignmentAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid taskId, Guid volId, CancellationToken _) =>
                _assignments.FirstOrDefault(a => a.VolunteerTaskId == taskId && a.VolunteerId == volId));
        _volunteers.Setup(v => v.GetAssignmentByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => _assignments.FirstOrDefault(a => a.Id == id));
        _volunteers.Setup(v => v.AddAssignmentAsync(It.IsAny<TaskAssignment>(), It.IsAny<CancellationToken>()))
            .Callback<TaskAssignment, CancellationToken>((a, _) => _assignments.Add(a))
            .Returns(Task.CompletedTask);
        _volunteers.Setup(v => v.ListSkillsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Skill>());
        _volunteers.Setup(v => v.GetVolunteerSkillsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<VolunteerSkill>());

        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<VolunteerOnlineStatusDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<VolunteerOnlineStatusDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<MyVolunteerAssignmentDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<MyVolunteerAssignmentDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<TaskAssignmentDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<TaskAssignmentDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> fn, CancellationToken ct) => fn(ct));

        return new VolunteerService(
            _volunteers.Object, _users.Object, _contextRepo.Object, _recommendations.Object,
            new VolunteerMatchingStrategy(), _mapService.Object, _audit.Object, _events.Object, _uow.Object);
    }

    private Volunteer VerifiedVolunteer(VolunteerStatus status = VolunteerStatus.Available) => new()
    {
        Id = Guid.NewGuid(), UserId = _citizen.Id, VerificationStatus = VerificationStatus.Verified,
        Status = status, MaxTravelKm = 25m, HomeLatitude = 6.9271m, HomeLongitude = 79.8612m
    };

    private static VolunteerTask OpenTask(int needed = 2) => new()
    {
        Id = Guid.NewGuid(), CrisisEventId = Guid.NewGuid(), Title = "Sandbag filling", Description = "Help fill sandbags.",
        Status = VolunteerTaskStatus.Assigned, VolunteersNeeded = needed,
        Latitude = 6.95m, Longitude = 79.88m,
        StartsAtUtc = DateTime.UtcNow.AddHours(2), EndsAtUtc = DateTime.UtcNow.AddHours(6)
    };

    [Fact]
    public async Task GoOffline_KeepsAcceptedAssignments_AndReportsThem()
    {
        var vol = VerifiedVolunteer(VolunteerStatus.OnTask);
        var task = OpenTask();
        _assignments.Add(new TaskAssignment { VolunteerTaskId = task.Id, VolunteerId = vol.Id, Status = AssignmentStatus.Accepted });

        var status = await Sut(vol, task).SetMyOnlineStatusAsync(_citizen.Id, new UpdateVolunteerOnlineStatusRequest(false), null);

        Assert.False(status.Online);
        Assert.Equal(VolunteerStatus.Unavailable, vol.Status);
        Assert.Equal(1, status.ActiveAssignments);
        Assert.Equal(AssignmentStatus.Accepted, _assignments.Single().Status); // not cancelled
    }

    [Fact]
    public async Task GoOnline_WithActiveAssignment_BecomesOnTask()
    {
        var vol = VerifiedVolunteer(VolunteerStatus.Unavailable);
        var task = OpenTask();
        _assignments.Add(new TaskAssignment { VolunteerTaskId = task.Id, VolunteerId = vol.Id, Status = AssignmentStatus.Accepted });

        var status = await Sut(vol, task).SetMyOnlineStatusAsync(_citizen.Id, new UpdateVolunteerOnlineStatusRequest(true), null);

        Assert.True(status.Online);
        Assert.Equal(VolunteerStatus.OnTask, vol.Status);
    }

    [Fact]
    public async Task GoOnline_PendingVerification_Throws422()
    {
        var vol = VerifiedVolunteer(VolunteerStatus.Unavailable);
        vol.VerificationStatus = VerificationStatus.Pending;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Sut(vol).SetMyOnlineStatusAsync(_citizen.Id, new UpdateVolunteerOnlineStatusRequest(true), null));
        Assert.Equal(422, ex.StatusCode);
    }

    [Fact]
    public async Task Opportunities_ExcludeTasksAlreadyRespondedTo_AndFullOrEndedTasks()
    {
        var vol = VerifiedVolunteer();
        var open = OpenTask();
        var declined = OpenTask();
        var full = OpenTask(needed: 1);
        var ended = OpenTask();
        ended.EndsAtUtc = DateTime.UtcNow.AddMinutes(-5);
        _assignments.Add(new TaskAssignment { VolunteerTaskId = declined.Id, VolunteerId = vol.Id, Status = AssignmentStatus.Declined });
        _assignments.Add(new TaskAssignment { VolunteerTaskId = full.Id, VolunteerId = Guid.NewGuid(), Status = AssignmentStatus.Accepted });

        var result = await Sut(vol, open, declined, full, ended).ListMyOpportunitiesAsync(_citizen.Id);

        Assert.True(result.CanAccept);
        var only = Assert.Single(result.Items);
        Assert.Equal(open.Id, only.TaskId);
        Assert.Equal(2, only.SpotsRemaining);
        Assert.NotNull(only.DistanceKm);
    }

    [Fact]
    public async Task AcceptOpportunity_CreatesAcceptedAssignment_NoAutoAssignment()
    {
        var vol = VerifiedVolunteer();
        var task = OpenTask();

        var mine = await Sut(vol, task).AcceptOpportunityAsync(_citizen.Id, task.Id, null);

        Assert.Equal(AssignmentStatus.Accepted, mine.Status);
        Assert.Equal(VolunteerStatus.OnTask, vol.Status);
        Assert.Equal(VolunteerTaskStatus.Accepted, task.Status);
        Assert.Single(_assignments);
    }

    [Fact]
    public async Task AcceptOpportunity_WhileOffline_Throws422()
    {
        var vol = VerifiedVolunteer(VolunteerStatus.Unavailable);
        var task = OpenTask();

        var ex = await Assert.ThrowsAsync<AppException>(() => Sut(vol, task).AcceptOpportunityAsync(_citizen.Id, task.Id, null));
        Assert.Equal(422, ex.StatusCode);
        Assert.Empty(_assignments);
    }

    [Fact]
    public async Task DeclineOpportunity_HidesItFromFeed()
    {
        var vol = VerifiedVolunteer();
        var task = OpenTask();
        var sut = Sut(vol, task);

        await sut.DeclineOpportunityAsync(_citizen.Id, task.Id, null);
        var result = await sut.ListMyOpportunitiesAsync(_citizen.Id);

        Assert.Equal(AssignmentStatus.Declined, _assignments.Single().Status);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task CoordinatorOffer_ToOfflineVolunteer_Throws422()
    {
        var vol = VerifiedVolunteer(VolunteerStatus.Unavailable);
        var task = OpenTask();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Sut(vol, task).OfferAssignmentAsync(_coordinator.Id, task.Id, new OfferTaskAssignmentRequest(vol.Id), null));
        Assert.Equal(422, ex.StatusCode);
    }

    [Fact]
    public async Task AcceptInvitation_WhileOffline_Throws422_DeclineStillAllowed()
    {
        var vol = VerifiedVolunteer(VolunteerStatus.Unavailable);
        var task = OpenTask();
        var invite = new TaskAssignment { VolunteerTaskId = task.Id, VolunteerId = vol.Id, Status = AssignmentStatus.Offered };
        _assignments.Add(invite);
        var sut = Sut(vol, task);

        var ex = await Assert.ThrowsAsync<AppException>(() => sut.AcceptAssignmentAsync(_citizen.Id, invite.Id, null));
        Assert.Equal(422, ex.StatusCode);

        var declined = await sut.DeclineAssignmentAsync(_citizen.Id, invite.Id, null);
        Assert.Equal(AssignmentStatus.Declined, declined.Status);
    }

    [Fact]
    public async Task CompletingWorkWhileOffline_StaysOffline()
    {
        var vol = VerifiedVolunteer(VolunteerStatus.Unavailable);
        var task = OpenTask();
        var active = new TaskAssignment { VolunteerTaskId = task.Id, VolunteerId = vol.Id, Status = AssignmentStatus.Accepted };
        _assignments.Add(active);

        await Sut(vol, task).CompleteAssignmentAsync(_citizen.Id, active.Id, new CompleteTaskAssignmentRequest(3m), null);

        Assert.Equal(AssignmentStatus.Completed, active.Status);
        Assert.Equal(VolunteerStatus.Unavailable, vol.Status);
    }

    [Fact]
    public void MatchingStrategy_ExcludesOfflineVolunteers()
    {
        var task = OpenTask();
        var online = VerifiedVolunteer();
        var offline = VerifiedVolunteer(VolunteerStatus.Unavailable);

        var matches = new VolunteerMatchingStrategy().RankVolunteers(new VolunteerMatchingContext(
            task,
            "en",
            new[] { online, offline },
            new Dictionary<Guid, string>(),
            new Dictionary<Guid, IReadOnlyList<VolunteerSkill>>(),
            new Dictionary<Guid, IReadOnlyList<VolunteerAvailability>>(),
            new Dictionary<Guid, decimal>()));

        Assert.Contains(matches, m => m.VolunteerId == online.Id);
        Assert.DoesNotContain(matches, m => m.VolunteerId == offline.Id);
    }
}
