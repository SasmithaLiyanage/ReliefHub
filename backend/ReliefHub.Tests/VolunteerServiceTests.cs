using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.DTOs.Volunteers;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Application.Strategies;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using Xunit;

namespace ReliefHub.Tests;

public class VolunteerServiceTests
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
        Id = Guid.NewGuid(),
        Email = "volunteer_coordinator@reliefhub.org",
        FullName = "Suresh Kumar",
        Role = UserRole.VolunteerCoordinator,
        IsActive = true
    };

    private readonly User _citizen = new()
    {
        Id = Guid.NewGuid(),
        Email = "citizen@reliefhub.org",
        FullName = "Kavindi Perera",
        Role = UserRole.Citizen,
        IsActive = true
    };

    private VolunteerService Sut()
    {
        _users.Setup(u => u.GetByIdAsync(_coordinator.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_coordinator);
        _users.Setup(u => u.GetByIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_citizen);
        _users.Setup(u => u.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<User> { _coordinator, _citizen });

        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<VolunteerDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<VolunteerDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<TaskAssignmentDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<TaskAssignmentDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<VolunteerMatchResponseDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<VolunteerMatchResponseDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<MobilizationCommunicationDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<MobilizationCommunicationDto>> fn, CancellationToken ct) => fn(ct));

        return new VolunteerService(
            _volunteers.Object,
            _users.Object,
            _contextRepo.Object,
            _recommendations.Object,
            new VolunteerMatchingStrategy(),
            _mapService.Object,
            _audit.Object,
            _events.Object,
            _uow.Object);
    }

    [Fact]
    public async Task Register_And_VerifyByVolunteerCoordinator_TransitionsPendingToVerifiedAndAvailable()
    {
        Volunteer? stored = null;
        var skill = new Skill { Id = Guid.NewGuid(), Name = "First Aid", Category = "Medical" };
        var storedSkills = new List<VolunteerSkill>();
        var storedAvails = new List<VolunteerAvailability>();

        _volunteers.Setup(v => v.GetByUserIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() => stored);
        _volunteers.Setup(v => v.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => stored);
        _volunteers.Setup(v => v.AddAsync(It.IsAny<Volunteer>(), It.IsAny<CancellationToken>()))
            .Callback<Volunteer, CancellationToken>((vol, _) => stored = vol)
            .Returns(Task.CompletedTask);
        _volunteers.Setup(v => v.GetSkillByNameAsync("First Aid", It.IsAny<CancellationToken>())).ReturnsAsync(skill);
        _volunteers.Setup(v => v.ListSkillsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { skill });
        _volunteers.Setup(v => v.ReplaceVolunteerSkillsAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<VolunteerSkill>>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, IEnumerable<VolunteerSkill>, CancellationToken>((_, s, _) => { storedSkills.Clear(); storedSkills.AddRange(s); })
            .Returns(Task.CompletedTask);
        _volunteers.Setup(v => v.GetVolunteerSkillsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => storedSkills);
        _volunteers.Setup(v => v.ReplaceAvailabilitiesAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<VolunteerAvailability>>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, IEnumerable<VolunteerAvailability>, CancellationToken>((_, a, _) => { storedAvails.Clear(); storedAvails.AddRange(a); })
            .Returns(Task.CompletedTask);
        _volunteers.Setup(v => v.GetAvailabilitiesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => storedAvails);
        _volunteers.Setup(v => v.GetAllAssignmentsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<TaskAssignment>());

        var sut = Sut();
        var registered = await sut.RegisterAsync(_citizen.Id, new RegisterVolunteerRequest(
            Phone: "+94771234567",
            Skills: [new VolunteerSkillInput("First Aid", 4)],
            Availability: [new VolunteerAvailabilityDto(1, "08:00", "17:00")],
            Location: new GeoLocationDto(6.9687m, 79.9221m)), null);

        Assert.Equal(VerificationStatus.Pending, registered.VerificationStatus);
        Assert.Equal(VolunteerStatus.Unavailable, registered.Status);
        Assert.Single(registered.Skills);

        // Citizen cannot verify themselves -> 403
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sut.VerifyAsync(_citizen.Id, registered.Id, new VerifyVolunteerRequest(VerificationStatus.Verified), null));
        Assert.Equal(403, ex.StatusCode);

        // VolunteerCoordinator verifies -> Verified & Available
        var verified = await sut.VerifyAsync(_coordinator.Id, registered.Id, new VerifyVolunteerRequest(VerificationStatus.Verified), null);
        Assert.Equal(VerificationStatus.Verified, verified.VerificationStatus);
        Assert.Equal(VolunteerStatus.Available, verified.Status);
    }

    [Fact]
    public async Task AssignmentLifecycle_OfferAcceptCompleteWithHours_UpdatesStatusesAndHours()
    {
        var vol = new Volunteer { Id = Guid.NewGuid(), UserId = _citizen.Id, VerificationStatus = VerificationStatus.Verified, Status = VolunteerStatus.Available };
        var task = new VolunteerTask { Id = Guid.NewGuid(), Title = "Water distribution", Status = VolunteerTaskStatus.Assigned, StartsAtUtc = DateTime.UtcNow, EndsAtUtc = DateTime.UtcNow.AddHours(4) };
        TaskAssignment? assignment = null;

        _volunteers.Setup(v => v.GetTaskByIdAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _volunteers.Setup(v => v.GetByIdAsync(vol.Id, It.IsAny<CancellationToken>())).ReturnsAsync(vol);
        _volunteers.Setup(v => v.GetAssignmentAsync(task.Id, vol.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() => assignment);
        _volunteers.Setup(v => v.AddAssignmentAsync(It.IsAny<TaskAssignment>(), It.IsAny<CancellationToken>()))
            .Callback<TaskAssignment, CancellationToken>((a, _) => assignment = a)
            .Returns(Task.CompletedTask);
        _volunteers.Setup(v => v.GetAssignmentByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => assignment);
        _volunteers.Setup(v => v.GetAssignmentsForTaskAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() => assignment is null ? Array.Empty<TaskAssignment>() : [assignment]);
        _volunteers.Setup(v => v.GetAllAssignmentsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => assignment is null ? Array.Empty<TaskAssignment>() : [assignment]);

        var sut = Sut();
        var offered = await sut.OfferAssignmentAsync(_coordinator.Id, task.Id, new OfferTaskAssignmentRequest(vol.Id), null);
        Assert.Equal(AssignmentStatus.Offered, offered.Status);

        var accepted = await sut.AcceptAssignmentAsync(_citizen.Id, offered.Id, null);
        Assert.Equal(AssignmentStatus.Accepted, accepted.Status);
        Assert.Equal(VolunteerStatus.OnTask, vol.Status);
        Assert.Equal(VolunteerTaskStatus.Accepted, task.Status);

        var completed = await sut.CompleteAssignmentAsync(_citizen.Id, offered.Id, new CompleteTaskAssignmentRequest(4.5m), null);
        Assert.Equal(AssignmentStatus.Completed, completed.Status);
        Assert.Equal(4.5m, completed.HoursWorked);
        Assert.Equal(VolunteerStatus.Available, vol.Status);
        Assert.Equal(VolunteerTaskStatus.Completed, task.Status);
    }

    [Fact]
    public async Task Match_StrategyRanksSkillAvailabilityDistanceLanguage_AndHumanApproveCreatesOffer()
    {
        var skillId = Guid.NewGuid();
        var taskStart = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc); // Monday 09:00-13:00
        var task = new VolunteerTask
        {
            Id = Guid.NewGuid(),
            Title = "Medical outreach Kelaniya",
            RequiredSkillId = skillId,
            Latitude = 6.9687m,
            Longitude = 79.9221m,
            StartsAtUtc = taskStart,
            EndsAtUtc = taskStart.AddHours(4),
            RequestId = Guid.NewGuid()
        };

        var bestUser = new User { Id = Guid.NewGuid(), FullName = "Best Responder", Role = UserRole.Citizen, IsActive = true };
        var farUser = new User { Id = Guid.NewGuid(), FullName = "Out of Range", Role = UserRole.Citizen, IsActive = true };
        var unverifiedUser = new User { Id = Guid.NewGuid(), FullName = "Unverified", Role = UserRole.Citizen, IsActive = true };

        var bestVol = new Volunteer
        {
            Id = Guid.NewGuid(),
            UserId = bestUser.Id,
            VerificationStatus = VerificationStatus.Verified,
            Status = VolunteerStatus.Available,
            HomeLatitude = 6.9700m,
            HomeLongitude = 79.9230m,
            MaxTravelKm = 25m,
            Languages = "si,en"
        };
        var farVol = new Volunteer
        {
            Id = Guid.NewGuid(),
            UserId = farUser.Id,
            VerificationStatus = VerificationStatus.Verified,
            Status = VolunteerStatus.Available,
            HomeLatitude = 7.7310m, // Batticaloa (~190km away)
            HomeLongitude = 81.6747m,
            MaxTravelKm = 20m,
            Languages = "en"
        };
        var unverifiedVol = new Volunteer
        {
            Id = Guid.NewGuid(),
            UserId = unverifiedUser.Id,
            VerificationStatus = VerificationStatus.Pending,
            Status = VolunteerStatus.Available,
            HomeLatitude = 6.9687m,
            HomeLongitude = 79.9221m,
            MaxTravelKm = 30m,
            Languages = "si,en"
        };

        _volunteers.Setup(v => v.GetTaskByIdAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _contextRepo.Setup(c => c.GetRequestByIdAsync(task.RequestId.Value, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AssistanceRequest { Id = task.RequestId.Value, Language = "si" });
        _volunteers.Setup(v => v.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { farVol, unverifiedVol, bestVol });
        _users.Setup(u => u.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<User> { _coordinator, bestUser, farUser, unverifiedUser });
        _volunteers.Setup(v => v.GetAllVolunteerSkillsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[]
        {
            new VolunteerSkill { VolunteerId = bestVol.Id, SkillId = skillId, Level = 5 },
            new VolunteerSkill { VolunteerId = farVol.Id, SkillId = skillId, Level = 2 }
        });
        _volunteers.Setup(v => v.GetAllAvailabilitiesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[]
        {
            new VolunteerAvailability { VolunteerId = bestVol.Id, DayOfWeek = DayOfWeek.Monday, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(14, 0) }
        });

        _mapService.Setup(m => m.GetRouteAsync(It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((decimal fLat, decimal fLng, decimal tLat, decimal tLng, CancellationToken _) =>
                new RouteResultDto(GeoDistance.CalculateKm(fLat, fLng, tLat, tLng), 10, "haversine_fallback", true));

        AiRecommendation? savedRec = null;
        _recommendations.Setup(r => r.AddAsync(It.IsAny<AiRecommendation>(), It.IsAny<CancellationToken>()))
            .Callback<AiRecommendation, CancellationToken>((r, _) => savedRec = r)
            .Returns(Task.CompletedTask);

        var sut = Sut();
        var matchRes = await sut.MatchAsync(_coordinator.Id, task.Id, null);

        // Unverified volunteer excluded; bestVol ranked #1 ahead of farVol
        Assert.Equal(2, matchRes.Matches.Count);
        Assert.Equal(bestVol.Id, matchRes.Matches[0].VolunteerId);
        Assert.True(matchRes.Matches[0].Constraints.Distance.Met);
        Assert.False(matchRes.Matches[1].Constraints.Distance.Met);
        Assert.Equal(RecommendationStatus.Pending, matchRes.Status);
        Assert.NotNull(savedRec);

        // Human approval creates TaskAssignment
        _recommendations.Setup(r => r.GetByIdAsync(savedRec!.Id, It.IsAny<CancellationToken>())).ReturnsAsync(savedRec);
        _volunteers.Setup(v => v.GetByIdAsync(bestVol.Id, It.IsAny<CancellationToken>())).ReturnsAsync(bestVol);
        _volunteers.Setup(v => v.GetAssignmentAsync(task.Id, bestVol.Id, It.IsAny<CancellationToken>())).ReturnsAsync((TaskAssignment?)null);
        _volunteers.Setup(v => v.AddAssignmentAsync(It.IsAny<TaskAssignment>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var assignment = await sut.ApproveMatchAsync(_coordinator.Id, savedRec.Id, null, null);
        Assert.Equal(bestVol.Id, assignment.VolunteerId);
        Assert.Equal(AssignmentStatus.Offered, assignment.Status);
        Assert.Equal(RecommendationStatus.Approved, savedRec.Status);
    }

    [Fact]
    public async Task Mobilize_FiltersBySkillAndCrisis_AndCreatesCommunicationBatch()
    {
        var crisisId = Guid.NewGuid();
        var skillId = Guid.NewGuid();
        var v1 = new Volunteer { Id = Guid.NewGuid(), CrisisEventId = crisisId, VerificationStatus = VerificationStatus.Verified, Status = VolunteerStatus.Available };
        var v2 = new Volunteer { Id = Guid.NewGuid(), CrisisEventId = crisisId, VerificationStatus = VerificationStatus.Verified, Status = VolunteerStatus.Unavailable };

        _volunteers.Setup(v => v.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { v1, v2 });
        _volunteers.Setup(v => v.ListSkillsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { new Skill { Id = skillId, Name = "First Aid" } });
        _volunteers.Setup(v => v.GetAllVolunteerSkillsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { new VolunteerSkill { VolunteerId = v1.Id, SkillId = skillId, Level = 4 } });
        _contextRepo.Setup(c => c.AddCommunicationBatchAsync(It.IsAny<CommunicationBatch>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var res = await Sut().MobilizeAsync(_coordinator.Id, new MobilizeVolunteersRequest(
            Message: "Report to Kelaniya Relief Centre",
            Subject: "Urgent Medical Mobilization",
            Channels: [CommunicationType.Sms],
            Skill: "First Aid",
            CrisisEventId: crisisId), null);

        Assert.Equal(1, res.RecipientCount);
        Assert.Equal(CommunicationStatus.Sent, res.Status);
        _events.Verify(e => e.PublishAsync(It.Is<IDomainEvent>(ev => ev.EventType == "AnnouncementPublished"), It.IsAny<CancellationToken>()), Times.Once);
    }
}
