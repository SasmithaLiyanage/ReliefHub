using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Admin;
using ReliefHub.Application.DTOs.Donations;
using ReliefHub.Application.DTOs.Notifications;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Application.Services.Notifications;
using ReliefHub.Application.Strategies;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Services;
using Xunit;

namespace ReliefHub.Tests;

public class ModuleETests
{
    private readonly User _donorOfficer = new()
    {
        Id = Guid.NewGuid(),
        Email = "donor_officer@reliefhub.org",
        FullName = "Maya de Alwis",
        Phone = "+94771230006",
        Role = UserRole.DonorOfficer,
        IsActive = true
    };

    private readonly User _citizen = new()
    {
        Id = Guid.NewGuid(),
        Email = "citizen@reliefhub.org",
        FullName = "Kavindi Perera",
        Phone = "+94771234567",
        Role = UserRole.Citizen,
        IsActive = true
    };

    private readonly User _coordinator = new()
    {
        Id = Guid.NewGuid(),
        Email = "emergency_coordinator@reliefhub.org",
        FullName = "Nadeesha Perera",
        Phone = "+94771230001",
        Role = UserRole.EmergencyCoordinator,
        IsActive = true
    };

    private static void SetupTransactionPassThrough(Mock<IUnitOfWork> uow)
    {
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<DonationDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<DonationDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<DonationAllocationDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<DonationAllocationDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<EmergencyAnnouncementDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<EmergencyAnnouncementDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<EmergencyAnnouncement>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<EmergencyAnnouncement>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<CommunicationBatch>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<CommunicationBatch>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<CrisisEventDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<CrisisEventDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ExpenditureDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<ExpenditureDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> fn, CancellationToken ct) => fn(ct));
    }

    // ─── 1. Notification Idempotency Tests ───────────────────────────────────

    [Fact]
    public async Task Notification_SameEventProcessedTwice_SendsOnceAndSkipsDuplicate()
    {
        var notifRepo = new Mock<INotificationRepository>();
        var annRepo = new Mock<IAnnouncementRepository>();
        var commRepo = new Mock<ICommunicationRepository>();
        var adminRepo = new Mock<IAdminRepository>();
        var userRepo = new Mock<IUserRepository>();
        var audit = new Mock<IAuditService>();
        var events = new Mock<IDomainEventPublisher>();
        var uow = new Mock<IUnitOfWork>();

        userRepo.Setup(u => u.GetByIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_citizen);
        notifRepo.Setup(n => n.GetHouseholdByUserIdAsync(_citizen.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((HouseholdProfile?)null);

        var insertedKeys = new HashSet<(Guid, Guid, NotificationChannel)>();
        notifRepo.Setup(n => n.ExistsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<NotificationChannel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid eid, Guid uid, NotificationChannel ch, CancellationToken _) => insertedKeys.Contains((eid, uid, ch)));
        notifRepo.Setup(n => n.TryInsertAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Notification n, CancellationToken _) => insertedKeys.Add((n.EventId, n.RecipientUserId, n.Channel)));

        var inAppChannel = new Mock<INotificationChannel>();
        inAppChannel.Setup(c => c.Channel).Returns(NotificationChannel.InApp);
        inAppChannel.Setup(c => c.SendAsync(It.IsAny<NotificationDispatchRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChannelSendResult(true, "inapp-1"));

        var factory = new NotificationChannelFactory(new[] { inAppChannel.Object });
        var templates = new NotificationTemplateService(commRepo.Object);
        var breaker = new NotificationCircuitBreaker();

        var sut = new NotificationService(
            notifRepo.Object, annRepo.Object, commRepo.Object, adminRepo.Object,
            userRepo.Object, factory, templates, breaker, audit.Object, events.Object, uow.Object,
            backoffDelay: _ => TimeSpan.Zero);

        var eventId = Guid.NewGuid();
        var trigger = new NotificationTriggerEvent(
            eventId, "RequestStatusChanged", _citizen.Id, "request.status_changed",
            NotificationType.Info, "/citizen", "en",
            new Dictionary<string, string> { ["referenceNumber"] = "REQ-2026-000123", ["fromStatus"] = "submitted", ["toStatus"] = "verified" },
            new[] { NotificationChannel.InApp });

        var firstRun = await sut.ProcessTriggerAsync(trigger);
        var secondRun = await sut.ProcessTriggerAsync(trigger);

        Assert.Single(firstRun);
        Assert.Equal(NotificationStatus.Sent, firstRun[0].Status);
        Assert.Single(secondRun);
        Assert.Equal(NotificationStatus.Skipped, secondRun[0].Status);
        inAppChannel.Verify(c => c.SendAsync(It.IsAny<NotificationDispatchRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Notification_UniqueConstraintViolationOnConcurrentInsert_SkipsWithoutSending()
    {
        var notifRepo = new Mock<INotificationRepository>();
        var annRepo = new Mock<IAnnouncementRepository>();
        var commRepo = new Mock<ICommunicationRepository>();
        var adminRepo = new Mock<IAdminRepository>();
        var userRepo = new Mock<IUserRepository>();
        var audit = new Mock<IAuditService>();
        var events = new Mock<IDomainEventPublisher>();
        var uow = new Mock<IUnitOfWork>();

        userRepo.Setup(u => u.GetByIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_citizen);
        notifRepo.Setup(n => n.ExistsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<NotificationChannel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        // Simulate DB unique index violation on concurrent insert
        notifRepo.Setup(n => n.TryInsertAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var smsChannel = new Mock<INotificationChannel>();
        smsChannel.Setup(c => c.Channel).Returns(NotificationChannel.Sms);

        var factory = new NotificationChannelFactory(new[] { smsChannel.Object });
        var templates = new NotificationTemplateService(commRepo.Object);
        var breaker = new NotificationCircuitBreaker();

        var sut = new NotificationService(
            notifRepo.Object, annRepo.Object, commRepo.Object, adminRepo.Object,
            userRepo.Object, factory, templates, breaker, audit.Object, events.Object, uow.Object,
            backoffDelay: _ => TimeSpan.Zero);

        var trigger = new NotificationTriggerEvent(
            Guid.NewGuid(), "ResourceAllocated", _citizen.Id, "resource.allocated",
            NotificationType.Success, "/resources", "en",
            new Dictionary<string, string> { ["referenceNumber"] = "REQ-1", ["resourceName"] = "Rice", ["quantity"] = "10", ["unit"] = "kg" },
            new[] { NotificationChannel.Sms });

        var outcomes = await sut.ProcessTriggerAsync(trigger);

        Assert.Single(outcomes);
        Assert.Equal(NotificationStatus.Skipped, outcomes[0].Status);
        smsChannel.Verify(c => c.SendAsync(It.IsAny<NotificationDispatchRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─── 2. Channel Failure, Retry, Dead-Letter & Circuit Breaker Tests ─────

    [Fact]
    public async Task Notification_TransientChannelFailure_RetriesAndSucceeds()
    {
        var notifRepo = new Mock<INotificationRepository>();
        var commRepo = new Mock<ICommunicationRepository>();
        var userRepo = new Mock<IUserRepository>();
        var audit = new Mock<IAuditService>();
        var events = new Mock<IDomainEventPublisher>();
        var uow = new Mock<IUnitOfWork>();

        userRepo.Setup(u => u.GetByIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_citizen);
        notifRepo.Setup(n => n.TryInsertAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var attempts = 0;
        var emailChannel = new Mock<INotificationChannel>();
        emailChannel.Setup(c => c.Channel).Returns(NotificationChannel.Email);
        emailChannel.Setup(c => c.SendAsync(It.IsAny<NotificationDispatchRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                attempts++;
                return attempts < 3
                    ? new ChannelSendResult(false, null, $"SMTP timeout #{attempts}")
                    : new ChannelSendResult(true, "sg-ok-3");
            });

        var sut = new NotificationService(
            notifRepo.Object, Mock.Of<IAnnouncementRepository>(), commRepo.Object, Mock.Of<IAdminRepository>(),
            userRepo.Object, new NotificationChannelFactory(new[] { emailChannel.Object }),
            new NotificationTemplateService(commRepo.Object), new NotificationCircuitBreaker(),
            audit.Object, events.Object, uow.Object, maxAttempts: 3, backoffDelay: _ => TimeSpan.Zero);

        var outcomes = await sut.ProcessTriggerAsync(new NotificationTriggerEvent(
            Guid.NewGuid(), "RequestStatusChanged", _citizen.Id, "request.status_changed",
            NotificationType.Info, null, "en",
            new Dictionary<string, string> { ["referenceNumber"] = "REQ-1", ["fromStatus"] = "submitted", ["toStatus"] = "approved" },
            new[] { NotificationChannel.Email }));

        Assert.Single(outcomes);
        Assert.Equal(NotificationStatus.Sent, outcomes[0].Status);
        Assert.Equal(3, outcomes[0].AttemptCount);
        Assert.Null(outcomes[0].LastError);
    }

    [Fact]
    public async Task Notification_ExhaustsRetries_DeadLettersAndOpensCircuitBreakerWithoutThrowing()
    {
        var notifRepo = new Mock<INotificationRepository>();
        var commRepo = new Mock<ICommunicationRepository>();
        var userRepo = new Mock<IUserRepository>();
        var audit = new Mock<IAuditService>();
        var events = new Mock<IDomainEventPublisher>();
        var uow = new Mock<IUnitOfWork>();

        userRepo.Setup(u => u.GetByIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_citizen);
        notifRepo.Setup(n => n.TryInsertAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var smsChannel = new Mock<INotificationChannel>();
        smsChannel.Setup(c => c.Channel).Returns(NotificationChannel.Sms);
        smsChannel.Setup(c => c.SendAsync(It.IsAny<NotificationDispatchRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Twilio gateway unreachable"));

        // Circuit breaker opens after 3 consecutive failures
        var breaker = new NotificationCircuitBreaker(failureThreshold: 3, openSeconds: 60);
        var sut = new NotificationService(
            notifRepo.Object, Mock.Of<IAnnouncementRepository>(), commRepo.Object, Mock.Of<IAdminRepository>(),
            userRepo.Object, new NotificationChannelFactory(new[] { smsChannel.Object }),
            new NotificationTemplateService(commRepo.Object), breaker,
            audit.Object, events.Object, uow.Object, maxAttempts: 3, backoffDelay: _ => TimeSpan.Zero);

        var first = await sut.ProcessTriggerAsync(new NotificationTriggerEvent(
            Guid.NewGuid(), "AnnouncementPublished", _citizen.Id, "announcement.published",
            NotificationType.Critical, null, "en",
            new Dictionary<string, string> { ["title"] = "Flood Alert", ["message"] = "Evacuate" },
            new[] { NotificationChannel.Sms }));

        Assert.Equal(NotificationStatus.Failed, first[0].Status);
        Assert.Equal(3, first[0].AttemptCount);
        Assert.Contains("Twilio gateway unreachable", first[0].LastError);
        Assert.True(breaker.IsOpen(NotificationChannel.Sms));

        // Second notification while circuit is open short-circuits without calling SendAsync again
        var second = await sut.ProcessTriggerAsync(new NotificationTriggerEvent(
            Guid.NewGuid(), "AnnouncementPublished", _citizen.Id, "announcement.published",
            NotificationType.Critical, null, "en",
            new Dictionary<string, string> { ["title"] = "Flood Alert 2", ["message"] = "Evacuate" },
            new[] { NotificationChannel.Sms }));

        Assert.Equal(NotificationStatus.Failed, second[0].Status);
        Assert.Contains("Circuit breaker open", second[0].LastError);
        smsChannel.Verify(c => c.SendAsync(It.IsAny<NotificationDispatchRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    // ─── 3. Factory Pattern & Multilingual Template Tests ────────────────────

    [Fact]
    public void NotificationChannelFactory_PicksChannelsPerUserContactAvailability()
    {
        var emailCh = Mock.Of<INotificationChannel>(c => c.Channel == NotificationChannel.Email);
        var smsCh = Mock.Of<INotificationChannel>(c => c.Channel == NotificationChannel.Sms);
        var inAppCh = Mock.Of<INotificationChannel>(c => c.Channel == NotificationChannel.InApp);
        var factory = new NotificationChannelFactory(new[] { emailCh, smsCh, inAppCh });

        var userWithAll = new User { Email = "a@b.lk", Phone = "+94771112222" };
        var userEmailOnly = new User { Email = "a@b.lk", Phone = null };
        var userMinimal = new User { Email = "", Phone = null };

        var allChannels = factory.SelectChannelsForUser(userWithAll, null);
        var emailChannels = factory.SelectChannelsForUser(userEmailOnly, null);
        var minimalChannels = factory.SelectChannelsForUser(userMinimal, null);

        Assert.Equal(3, allChannels.Count);
        Assert.Contains(NotificationChannel.Sms, allChannels);
        Assert.DoesNotContain(NotificationChannel.Sms, emailChannels);
        Assert.Contains(NotificationChannel.Email, emailChannels);
        Assert.Single(minimalChannels);
        Assert.Equal(NotificationChannel.InApp, minimalChannels[0]);
    }

    [Fact]
    public async Task NotificationTemplateService_ResolvesSinhalaTamilAndFallsBackWhenAiOffline()
    {
        var commRepo = new Mock<ICommunicationRepository>();
        var aiProvider = new Mock<IAiProvider>();
        aiProvider.Setup(a => a.AnalyzeRequestAsync(It.IsAny<AiTriageInput>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("AI offline"));

        var svc = new NotificationTemplateService(commRepo.Object, aiProvider.Object);

        var si = await svc.RenderAsync("request.status_changed", "si",
            new Dictionary<string, string> { ["referenceNumber"] = "REQ-100", ["fromStatus"] = "submitted", ["toStatus"] = "approved" });
        var ta = await svc.RenderAsync("request.status_changed", "ta",
            new Dictionary<string, string> { ["referenceNumber"] = "REQ-100", ["fromStatus"] = "submitted", ["toStatus"] = "approved" });
        var fallback = await svc.RenderAsync("custom.unknown_key", "si",
            new Dictionary<string, string> { ["title"] = "Alert", ["message"] = "Water dispatch ready" });

        Assert.Contains("REQ-100", si.Body);
        Assert.Equal("si", si.Language);
        Assert.Contains("REQ-100", ta.Body);
        Assert.Equal("ta", ta.Language);
        Assert.Equal("Water dispatch ready", fallback.Body);
        Assert.False(fallback.UsedAiTranslation);
    }

    // ─── 4. Donation Flagging, Idempotency & Transparency Tests ──────────────

    [Fact]
    public void DonationFlaggingStrategy_FlagsUnusualAmountRapidRepeatsAndMismatchedTotals()
    {
        var strategy = new DonationFlaggingStrategy();

        var largeAnon = new Donation { Type = DonationType.Monetary, Amount = 600_000m, Currency = "LKR" };
        var largeEval = strategy.EvaluateDonation(largeAnon, 5_000_000m, 50_000m, 0, isAnonymousDonor: true);
        Assert.True(largeEval.IsFlagged);
        Assert.Contains("anonymous", largeEval.Reason, StringComparison.OrdinalIgnoreCase);

        var rapidSmall = new Donation { Type = DonationType.Monetary, Amount = 5_000m, Currency = "LKR" };
        var rapidEval = strategy.EvaluateDonation(rapidSmall, 5_000_000m, 50_000m, recentDonationsByDonorCount: 3, isAnonymousDonor: false);
        Assert.True(rapidEval.IsFlagged);
        Assert.Contains("Rapid repeat", rapidEval.Reason, StringComparison.OrdinalIgnoreCase);

        var mismatchedMaterial = new Donation
        {
            Type = DonationType.Material,
            Quantity = 100m,
            Items = { new DonationItem { Name = "Rice", Quantity = 40m, Unit = "kg" } }
        };
        var mismatchEval = strategy.EvaluateDonation(mismatchedMaterial, 5_000_000m, 50_000m, 0, isAnonymousDonor: false);
        Assert.True(mismatchEval.IsFlagged);
        Assert.Contains("Mismatched material totals", mismatchEval.Reason);

        var normalDonation = new Donation { Type = DonationType.Monetary, Amount = 25_000m, Currency = "LKR" };
        var normalEval = strategy.EvaluateDonation(normalDonation, 5_000_000m, 50_000m, 0, isAnonymousDonor: false);
        Assert.False(normalEval.IsFlagged);
    }

    [Fact]
    public async Task DonationService_AllocateExceedingDonationAmount_FlagsDonationForHumanReview()
    {
        var donorRepo = new Mock<IDonorRepository>();
        var campaignRepo = new Mock<ICampaignRepository>();
        var donationRepo = new Mock<IDonationRepository>();
        var adminRepo = new Mock<IAdminRepository>();
        var userRepo = new Mock<IUserRepository>();
        var uow = new Mock<IUnitOfWork>();
        SetupTransactionPassThrough(uow);

        userRepo.Setup(u => u.GetByIdAsync(_donorOfficer.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_donorOfficer);

        var crisisId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        var donation = new Donation
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            DonorId = Guid.NewGuid(),
            DonorName = "Colombo Trust",
            Type = DonationType.Monetary,
            Amount = 50_000m,
            Currency = "LKR",
            Status = DonationStatus.Received
        };

        donationRepo.Setup(d => d.GetByIdAsync(donation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(donation);
        donationRepo.Setup(d => d.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { donation });
        donationRepo.Setup(d => d.GetTotalAllocatedForDonationAsync(donation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(0m);
        donationRepo.Setup(d => d.GetTotalAllocatedForCampaignAsync(campaignId, It.IsAny<CancellationToken>())).ReturnsAsync(0m);
        adminRepo.Setup(a => a.GetCrisisByIdAsync(crisisId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CrisisEvent { Id = crisisId, Name = "Kelani Flood" });

        var sut = new DonationService(
            donorRepo.Object, campaignRepo.Object, donationRepo.Object, adminRepo.Object,
            userRepo.Object, new SandboxPaymentGateway(), new DonationFlaggingStrategy(),
            Mock.Of<IAuditService>(), Mock.Of<IDomainEventPublisher>(), uow.Object);

        var result = await sut.AllocateDonationAsync(
            _donorOfficer.Id, donation.Id,
            new CreateDonationAllocationRequest(crisisId, 60_000m, "Emergency boat charter"), null);

        Assert.True(result.IsFlagged);
        Assert.True(donation.IsFlagged);
        Assert.Contains("Mismatched allocation total", result.FlagReason);
    }

    [Fact]
    public async Task DonationService_CreateWithRepeatedIdempotencyKey_DoesNotDuplicateOrChargeTwice()
    {
        var campaign = new Campaign
        {
            Id = Guid.NewGuid(),
            Name = "Kelani Flood Recovery",
            CrisisEventId = Guid.NewGuid(),
            TargetAmount = 5_000_000m,
            Status = CampaignStatus.Active
        };
        var existingDonation = new Donation
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            DonorId = Guid.NewGuid(),
            DonorName = "Kavindi Perera",
            Type = DonationType.Monetary,
            Amount = 25_000m,
            Currency = "LKR",
            IdempotencyKey = "don-idem-001",
            PaymentReference = "SBX-EXISTING"
        };

        var donationRepo = new Mock<IDonationRepository>();
        donationRepo.Setup(d => d.GetByIdempotencyKeyAsync("don-idem-001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingDonation);
        donationRepo.Setup(d => d.GetTotalAllocatedForDonationAsync(existingDonation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0m);

        var campaignRepo = new Mock<ICampaignRepository>();
        campaignRepo.Setup(c => c.GetByIdAsync(campaign.Id, It.IsAny<CancellationToken>())).ReturnsAsync(campaign);

        var gateway = new Mock<IPaymentGateway>();

        var sut = new DonationService(
            Mock.Of<IDonorRepository>(), campaignRepo.Object, donationRepo.Object, Mock.Of<IAdminRepository>(),
            Mock.Of<IUserRepository>(), gateway.Object, new DonationFlaggingStrategy(),
            Mock.Of<IAuditService>(), Mock.Of<IDomainEventPublisher>(), Mock.Of<IUnitOfWork>());

        var result = await sut.CreateDonationAsync(
            _citizen.Id,
            new CreateDonationRequest(DonationType.Monetary, 25_000m, "LKR", CampaignId: campaign.Id),
            "don-idem-001", null);

        Assert.Equal(existingDonation.Id, result.Id);
        Assert.Equal("SBX-EXISTING", result.PaymentReference);
        gateway.Verify(g => g.ChargeAsync(It.IsAny<PaymentChargeRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DonationService_PublicTransparency_HidesAnonymousDonorIdentity()
    {
        var campaignId = Guid.NewGuid();
        var anonDonor = new Donor { Id = Guid.NewGuid(), DisplayName = "Secret Name", Email = "secret@example.lk", IsAnonymous = true };
        var namedDonor = new Donor { Id = Guid.NewGuid(), DisplayName = "Lanka Relief Trust", Email = "trust@example.lk", IsAnonymous = false };

        var donations = new[]
        {
            new Donation { Id = Guid.NewGuid(), CampaignId = campaignId, DonorId = anonDonor.Id, DonorName = "Secret Name", Type = DonationType.Monetary, Amount = 100_000m, Currency = "LKR" },
            new Donation { Id = Guid.NewGuid(), CampaignId = campaignId, DonorId = namedDonor.Id, DonorName = "Lanka Relief Trust", Type = DonationType.Monetary, Amount = 50_000m, Currency = "LKR" }
        };

        var donorRepo = new Mock<IDonorRepository>();
        donorRepo.Setup(d => d.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { anonDonor, namedDonor });

        var campaignRepo = new Mock<ICampaignRepository>();
        campaignRepo.Setup(c => c.GetByIdAsync(campaignId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Campaign { Id = campaignId, Name = "Badulla Fund", TargetAmount = 500_000m, Currency = "LKR" });

        var donationRepo = new Mock<IDonationRepository>();
        donationRepo.Setup(d => d.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(donations);
        donationRepo.Setup(d => d.GetTotalAllocatedForCampaignAsync(campaignId, It.IsAny<CancellationToken>())).ReturnsAsync(80_000m);
        donationRepo.Setup(d => d.ListExpendituresAsync(campaignId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new Expenditure { CampaignId = campaignId, Amount = 30_000m, Category = "Food", Description = "Rice" } });

        var sut = new DonationService(
            donorRepo.Object, campaignRepo.Object, donationRepo.Object, Mock.Of<IAdminRepository>(),
            Mock.Of<IUserRepository>(), new SandboxPaymentGateway(), new DonationFlaggingStrategy(),
            Mock.Of<IAuditService>(), Mock.Of<IDomainEventPublisher>(), Mock.Of<IUnitOfWork>());

        var report = await sut.GetCampaignTransparencyAsync(campaignId);

        Assert.Equal(150_000m, report.TotalRaised);
        Assert.Equal(80_000m, report.TotalAllocated);
        Assert.Equal(30_000m, report.TotalSpent);
        Assert.Equal(120_000m, report.RemainingBalance);
        Assert.Contains(report.RecentContributions, c => c.DonorDisplayName == "Anonymous");
        Assert.Contains(report.RecentContributions, c => c.DonorDisplayName == "Lanka Relief Trust");
        Assert.DoesNotContain(report.RecentContributions, c => c.DonorDisplayName == "Secret Name");
    }

    // ─── 5. KPI & Forecast Calculations Tests ────────────────────────────────

    [Fact]
    public async Task AnalyticsService_ComputesKpisAndDemandForecastAccurately()
    {
        var now = DateTime.UtcNow;
        var requests = new[]
        {
            new AssistanceRequest { Category = RequestCategory.Food, Priority = Priority.Critical, Status = RequestStatus.UnderReview, CreatedAtUtc = now.AddHours(-10), UpdatedAtUtc = now.AddHours(-6), DueByUtc = now.AddHours(-1) },
            new AssistanceRequest { Category = RequestCategory.Food, Priority = Priority.High, Status = RequestStatus.Escalated, CreatedAtUtc = now.AddHours(-8), UpdatedAtUtc = now.AddHours(-4), DueByUtc = now.AddHours(6) },
            new AssistanceRequest { Category = RequestCategory.Water, Priority = Priority.Medium, Status = RequestStatus.Closed, CreatedAtUtc = now.AddHours(-6), UpdatedAtUtc = now.AddHours(-2), ClosedAtUtc = now.AddHours(-2) },
            new AssistanceRequest { Category = RequestCategory.Medical, Priority = Priority.Low, Status = RequestStatus.Delivered, CreatedAtUtc = now.AddDays(-2), UpdatedAtUtc = now.AddDays(-1), ClosedAtUtc = now.AddDays(-1) }
        };

        var inventory = new[]
        {
            new InventoryItem { QuantityTotal = 1000m, QuantityReserved = 250m },
            new InventoryItem { QuantityTotal = 500m, QuantityReserved = 200m }
        };

        var shelters = new[]
        {
            new Shelter { Capacity = 200, CurrentOccupancy = 150, Status = ShelterStatus.Open },
            new Shelter { Capacity = 100, CurrentOccupancy = 30, Status = ShelterStatus.Open }
        };

        var decisions = new[]
        {
            new HumanDecision { Decision = DecisionType.Approve },
            new HumanDecision { Decision = DecisionType.Modify },
            new HumanDecision { Decision = DecisionType.Approve },
            new HumanDecision { Decision = DecisionType.Reject }
        };

        var analyticsRepo = new Mock<IAnalyticsRepository>();
        analyticsRepo.Setup(a => a.ListRequestsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(requests);
        analyticsRepo.Setup(a => a.ListInventoryItemsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(inventory);
        analyticsRepo.Setup(a => a.ListSheltersAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(shelters);
        analyticsRepo.Setup(a => a.ListHumanDecisionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(decisions);
        analyticsRepo.Setup(a => a.ListAiRecommendationsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<AiRecommendation>());

        var sut = new AnalyticsService(
            analyticsRepo.Object, Mock.Of<IAdminRepository>(), Mock.Of<IUserRepository>(),
            Mock.Of<IAuditService>(), Mock.Of<IUnitOfWork>());

        var kpis = await sut.GetKpisAsync();
        var forecast = await sut.GetForecastAsync("food", 14);

        Assert.Equal(2, kpis.OpenCases);
        Assert.Equal(1, kpis.OverdueCases);
        Assert.Equal(1, kpis.EscalatedCases);
        Assert.Equal(1, kpis.CriticalCases);
        Assert.Equal(30.0m, kpis.ResourceUtilisation); // 450 / 1500 = 30%
        Assert.Equal(60.0m, kpis.ShelterOccupancyRate); // 180 / 300 = 60%
        Assert.Equal(50.0m, kpis.AiOverrideRate); // 2 / 4 = 50%
        Assert.Equal(9.00m, kpis.AvgResponseTimeHrs); // (4 + 4 + 4 + 24) / 4 = 9.0 hrs
        Assert.Equal(14, forecast.Count);
        Assert.All(forecast, f => Assert.True(f.LowerBound <= f.Predicted && f.Predicted <= f.UpperBound));
    }

    // ─── 6. Coordinator Role Guard Tests ─────────────────────────────────────

    [Fact]
    public async Task PublishAnnouncement_And_DeclareCrisis_EnforceEmergencyCoordinatorRole()
    {
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(u => u.GetByIdAsync(_citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_citizen);
        userRepo.Setup(u => u.GetByIdAsync(_coordinator.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_coordinator);

        var annId = Guid.NewGuid();
        var announcement = new EmergencyAnnouncement
        {
            Id = annId,
            CrisisEventId = Guid.NewGuid(),
            Title = "Flood Evacuation",
            Message = "Move to Kelaniya shelter.",
            Severity = Severity.Critical
        };

        var annRepo = new Mock<IAnnouncementRepository>();
        annRepo.Setup(a => a.GetByIdAsync(annId, It.IsAny<CancellationToken>())).ReturnsAsync(announcement);

        var notifRepo = new Mock<INotificationRepository>();
        notifRepo.Setup(n => n.ListActiveUsersAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<User>());

        var uow = new Mock<IUnitOfWork>();
        SetupTransactionPassThrough(uow);

        var notifService = new NotificationService(
            notifRepo.Object, annRepo.Object, Mock.Of<ICommunicationRepository>(), Mock.Of<IAdminRepository>(),
            userRepo.Object, new NotificationChannelFactory(Array.Empty<INotificationChannel>()),
            new NotificationTemplateService(Mock.Of<ICommunicationRepository>()),
            new NotificationCircuitBreaker(), Mock.Of<IAuditService>(), Mock.Of<IDomainEventPublisher>(), uow.Object);

        var forbiddenEx = await Assert.ThrowsAsync<AppException>(() => notifService.PublishAnnouncementAsync(_citizen.Id, annId, null));
        Assert.Equal(403, forbiddenEx.StatusCode);

        var published = await notifService.PublishAnnouncementAsync(_coordinator.Id, annId, null);
        Assert.True(published.IsPublished);
        Assert.Equal(_coordinator.Id, published.ApprovedByUserId);

        var crisisId = Guid.NewGuid();
        var adminRepo = new Mock<IAdminRepository>();
        adminRepo.Setup(a => a.GetCrisisByIdAsync(crisisId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CrisisEvent { Id = crisisId, Name = "Gampaha Flood", Status = CrisisStatus.Planned });
        adminRepo.Setup(a => a.ListOperationalAreasAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<OperationalArea>());
        adminRepo.Setup(a => a.GetRequestTotalsByCrisisAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<Guid, (int, int)>());

        var adminService = new AdminService(
            adminRepo.Object, notifRepo.Object, new NotificationChannelFactory(Array.Empty<INotificationChannel>()),
            userRepo.Object, Mock.Of<IAuditService>(), Mock.Of<IDomainEventPublisher>(), uow.Object);

        var crisisForbidden = await Assert.ThrowsAsync<AppException>(() => adminService.DeclareCrisisEventAsync(_citizen.Id, crisisId, null));
        Assert.Equal(403, crisisForbidden.StatusCode);

        var declared = await adminService.DeclareCrisisEventAsync(_coordinator.Id, crisisId, null);
        Assert.True(declared.IsActive);
        Assert.Equal(CrisisStatus.Active, declared.Status);
    }

    // ─── 7. Admin System Health & Expenditure Utilization Tests ──────────────

    [Fact]
    public async Task AdminService_SystemHealth_ReportsOutboxBacklogAndChannelStatus()
    {
        var adminRepo = new Mock<IAdminRepository>();
        adminRepo.Setup(a => a.GetHealthSnapshotAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((true, 12, 7, 1, new[]
            {
                new OutboxMessage { Id = Guid.NewGuid(), Type = "AnnouncementPublished", AttemptCount = 2, LastError = "Transient SMTP failure" }
            }));

        var notifRepo = new Mock<INotificationRepository>();
        notifRepo.Setup(n => n.ListFailedAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new Notification { Id = Guid.NewGuid(), Channel = NotificationChannel.Sms, AttemptCount = 3, LastError = "Dead-lettered" }
            });

        var inAppCh = new Mock<INotificationChannel>();
        inAppCh.Setup(c => c.Channel).Returns(NotificationChannel.InApp);
        inAppCh.Setup(c => c.GetHealth()).Returns(new NotificationChannelHealth("svc-inapp", "In-App", "operational", 5, null));

        var sut = new AdminService(
            adminRepo.Object, notifRepo.Object, new NotificationChannelFactory(new[] { inAppCh.Object }),
            Mock.Of<IUserRepository>(), Mock.Of<IAuditService>(), Mock.Of<IDomainEventPublisher>(), Mock.Of<IUnitOfWork>());

        var health = await sut.GetSystemHealthAsync();

        var db = Assert.Single(health, s => s.Id == "svc-db");
        Assert.Equal("operational", db.Status);

        var outbox = Assert.Single(health, s => s.Id == "svc-outbox");
        Assert.Equal("degraded", outbox.Status);
        Assert.Equal(7, outbox.OutboxBacklogCount);
        Assert.NotNull(outbox.RecentFailures);
        Assert.Equal(2, outbox.RecentFailures!.Count);
    }

    [Fact]
    public async Task DonationService_RecordExpenditure_TransitionsAllocatedDonationToUtilized()
    {
        var campaignId = Guid.NewGuid();
        var donation = new Donation
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            DonorId = Guid.NewGuid(),
            DonorName = "Colombo Relief",
            Type = DonationType.Monetary,
            Amount = 40_000m,
            Currency = "LKR",
            Status = DonationStatus.Allocated
        };

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(u => u.GetByIdAsync(_donorOfficer.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_donorOfficer);

        var campaignRepo = new Mock<ICampaignRepository>();
        campaignRepo.Setup(c => c.GetByIdAsync(campaignId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Campaign { Id = campaignId, Name = "Kelani Flood", TargetAmount = 100_000m });

        var donationRepo = new Mock<IDonationRepository>();
        donationRepo.Setup(d => d.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { donation });
        donationRepo.Setup(d => d.GetTotalSpentForCampaignAsync(campaignId, It.IsAny<CancellationToken>())).ReturnsAsync(0m);

        var uow = new Mock<IUnitOfWork>();
        SetupTransactionPassThrough(uow);

        var sut = new DonationService(
            Mock.Of<IDonorRepository>(), campaignRepo.Object, donationRepo.Object, Mock.Of<IAdminRepository>(),
            userRepo.Object, new SandboxPaymentGateway(), new DonationFlaggingStrategy(),
            Mock.Of<IAuditService>(), Mock.Of<IDomainEventPublisher>(), uow.Object);

        var exp = await sut.RecordExpenditureAsync(
            _donorOfficer.Id, campaignId,
            new CreateExpenditureRequest(40_000m, "Purchased rice and water", "Direct Aid"), null);

        Assert.Equal(40_000m, exp.Amount);
        Assert.Equal(DonationStatus.Utilized, donation.Status);
    }
}
