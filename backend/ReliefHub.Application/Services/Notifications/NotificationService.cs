using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Notifications;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Notifications;

/// <summary>
/// Resilient, idempotent notification orchestrator.
/// Uses Factory pattern (<see cref="INotificationChannelFactory"/>) for channel selection,
/// unique (EventId, RecipientUserId, Channel) duplicate suppression, exponential backoff retries,
/// circuit breaker protection, dead-lettering after N attempts, and EmergencyCoordinator approval for announcements.
/// </summary>
public class NotificationService : INotificationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly INotificationRepository _notifications;
    private readonly IAnnouncementRepository _announcements;
    private readonly ICommunicationRepository _communications;
    private readonly IAdminRepository _adminRepo;
    private readonly IUserRepository _users;
    private readonly INotificationChannelFactory _channelFactory;
    private readonly INotificationTemplateService _templates;
    private readonly INotificationCircuitBreaker _circuitBreaker;
    private readonly IAuditService _audit;
    private readonly IDomainEventPublisher _events;
    private readonly IUnitOfWork _uow;
    private readonly int _maxAttempts;
    private readonly Func<int, TimeSpan> _backoffDelay;

    public NotificationService(
        INotificationRepository notifications,
        IAnnouncementRepository announcements,
        ICommunicationRepository communications,
        IAdminRepository adminRepo,
        IUserRepository users,
        INotificationChannelFactory channelFactory,
        INotificationTemplateService templates,
        INotificationCircuitBreaker circuitBreaker,
        IAuditService audit,
        IDomainEventPublisher events,
        IUnitOfWork uow,
        int maxAttempts = 3,
        Func<int, TimeSpan>? backoffDelay = null)
    {
        _notifications = notifications;
        _announcements = announcements;
        _communications = communications;
        _adminRepo = adminRepo;
        _users = users;
        _channelFactory = channelFactory;
        _templates = templates;
        _circuitBreaker = circuitBreaker;
        _audit = audit;
        _events = events;
        _uow = uow;
        _maxAttempts = Math.Max(1, maxAttempts);
        _backoffDelay = backoffDelay ?? (attempt => TimeSpan.FromMilliseconds(100 * Math.Pow(2, attempt - 1)));
    }

    public async Task<PagedResult<AppNotificationDto>> ListMineAsync(Guid userId, NotificationFilterQuery query, CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, userId, ct);
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);

        var items = await _notifications.ListByUserAsync(userId, ct);
        IEnumerable<Notification> filtered = items;

        if (query.UnreadOnly == true)
            filtered = filtered.Where(n => !n.ReadAtUtc.HasValue);

        if (query.Type.HasValue)
            filtered = filtered.Where(n => n.Severity == query.Type.Value);

        var desc = !string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<Notification> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "severity" => desc ? filtered.OrderByDescending(n => n.Severity) : filtered.OrderBy(n => n.Severity),
            _ => desc ? filtered.OrderByDescending(n => n.CreatedAtUtc) : filtered.OrderBy(n => n.CreatedAtUtc)
        };

        var list = sorted.ToList();
        var pageItems = list.Skip((p - 1) * ps).Take(ps).Select(MapNotification).ToList();
        return new PagedResult<AppNotificationDto>(pageItems, list.Count, p, ps);
    }

    public async Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, userId, ct);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var notification = await _notifications.GetByIdAsync(notificationId, innerCt)
                ?? throw new AppException(404, "Notification not found.");

            if (notification.RecipientUserId != userId)
                throw new AppException(403, "You cannot modify another user's notification.");

            if (!notification.ReadAtUtc.HasValue)
            {
                notification.ReadAtUtc = DateTime.UtcNow;
                await _notifications.UpdateAsync(notification, innerCt);
                await _uow.SaveChangesAsync(innerCt);
            }
        }, ct);
    }

    public async Task MarkAllReadAsync(Guid userId, CancellationToken ct = default)
    {
        await RoleGuard.EnsureActiveUserAsync(_users, userId, ct);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var mine = await _notifications.ListByUserAsync(userId, innerCt);
            var now = DateTime.UtcNow;
            var changed = false;
            foreach (var n in mine.Where(x => !x.ReadAtUtc.HasValue))
            {
                n.ReadAtUtc = now;
                await _notifications.UpdateAsync(n, innerCt);
                changed = true;
            }
            if (changed)
                await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<IReadOnlyList<NotificationDispatchOutcome>> ProcessTriggerAsync(NotificationTriggerEvent trigger, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(trigger.RecipientUserId, ct);
        if (user == null || !user.IsActive)
            return Array.Empty<NotificationDispatchOutcome>();

        var household = await _notifications.GetHouseholdByUserIdAsync(user.Id, ct);
        var language = trigger.PreferredLanguage ?? household?.PreferredLanguage ?? "en";
        var rendered = await _templates.RenderAsync(trigger.TemplateKey, language, trigger.Variables, ct);
        var channels = _channelFactory.SelectChannelsForUser(user, household, trigger.PreferredChannels);

        var outcomes = new List<NotificationDispatchOutcome>(channels.Count);

        foreach (var channel in channels)
        {
            // Fast pre-check for duplicate (EventId, RecipientUserId, Channel)
            if (await _notifications.ExistsAsync(trigger.EventId, user.Id, channel, ct))
            {
                outcomes.Add(new NotificationDispatchOutcome(null, channel, NotificationStatus.Skipped, 0, "Duplicate notification skipped."));
                continue;
            }

            var entity = new Notification
            {
                RecipientUserId = user.Id,
                Severity = trigger.Severity,
                ActionUrl = trigger.ActionUrl,
                Channel = channel,
                TemplateKey = trigger.TemplateKey,
                Subject = rendered.Subject,
                Body = rendered.Body,
                Language = rendered.Language,
                EventId = trigger.EventId,
                Status = NotificationStatus.Pending,
                AttemptCount = 0,
                ScheduledAtUtc = DateTime.UtcNow,
                CreatedAtUtc = DateTime.UtcNow
            };

            // Atomic unique-constraint insert guard against concurrent duplicate processing
            var inserted = await _notifications.TryInsertAsync(entity, ct);
            if (!inserted)
            {
                outcomes.Add(new NotificationDispatchOutcome(null, channel, NotificationStatus.Skipped, 0, "Duplicate unique key constraint triggered."));
                continue;
            }

            var outcome = await DispatchWithResilienceAsync(entity, user, household, ct);
            outcomes.Add(outcome);
        }

        return outcomes;
    }

    public async Task HandleDomainEventAsync(string eventType, string payloadJson, CancellationToken ct = default)
    {
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;

            switch (eventType)
            {
                case EventTypes.RequestStatusChanged:
                {
                    var reqId = TryGetGuid(root, "requestId");
                    var recipientId = TryGetGuid(root, "requesterUserId") ?? TryGetGuid(root, "changedByUserId");
                    if (!recipientId.HasValue) return;
                    var eventId = DeriveDeterministicGuid($"{eventType}:{reqId}:{TryGetString(root, "toStatus")}");
                    await ProcessTriggerAsync(new NotificationTriggerEvent(
                        eventId,
                        eventType,
                        recipientId.Value,
                        "request.status_changed",
                        NotificationType.Info,
                        "/citizen",
                        null,
                        new Dictionary<string, string>
                        {
                            ["referenceNumber"] = TryGetString(root, "referenceNumber") ?? reqId?.ToString()[..8] ?? "Request",
                            ["fromStatus"] = TryGetString(root, "fromStatus") ?? "previous",
                            ["toStatus"] = TryGetString(root, "toStatus") ?? "updated",
                            ["note"] = TryGetString(root, "note") ?? string.Empty
                        }), ct);
                    break;
                }
                case "ResourceAllocated":
                {
                    var recipientId = TryGetGuid(root, "requesterUserId") ?? TryGetGuid(root, "allocatedByUserId");
                    if (!recipientId.HasValue) return;
                    var allocId = TryGetGuid(root, "allocationId") ?? Guid.NewGuid();
                    await ProcessTriggerAsync(new NotificationTriggerEvent(
                        allocId,
                        eventType,
                        recipientId.Value,
                        "resource.allocated",
                        NotificationType.Success,
                        "/resources",
                        null,
                        new Dictionary<string, string>
                        {
                            ["referenceNumber"] = TryGetString(root, "referenceNumber") ?? "Request",
                            ["resourceName"] = TryGetString(root, "resourceName") ?? "Relief items",
                            ["quantity"] = TryGetString(root, "quantity") ?? "1",
                            ["unit"] = TryGetString(root, "unit") ?? "units"
                        }), ct);
                    break;
                }
                case "ShelterAllocationCreated":
                case "ShelterOccupancyChanged":
                {
                    var recipientId = TryGetGuid(root, "recipientUserId") ?? TryGetGuid(root, "userId");
                    if (!recipientId.HasValue) return;
                    var shelterId = TryGetGuid(root, "shelterId") ?? Guid.NewGuid();
                    var occupancy = TryGetString(root, "occupancy") ?? "1";
                    var eventId = DeriveDeterministicGuid($"{eventType}:{shelterId}:{recipientId}:{occupancy}");
                    await ProcessTriggerAsync(new NotificationTriggerEvent(
                        eventId,
                        eventType,
                        recipientId.Value,
                        "shelter.assigned",
                        NotificationType.Success,
                        "/shelters",
                        null,
                        new Dictionary<string, string>
                        {
                            ["shelterName"] = TryGetString(root, "shelterName") ?? "Assigned Shelter",
                            ["peopleCount"] = TryGetString(root, "peopleCount") ?? occupancy,
                            ["status"] = TryGetString(root, "status") ?? "checked_in"
                        }), ct);
                    break;
                }
                case "AnnouncementPublished":
                {
                    var announcementId = TryGetGuid(root, "announcementId") ?? Guid.NewGuid();
                    var title = TryGetString(root, "title") ?? TryGetString(root, "subject") ?? "Emergency Announcement";
                    var message = TryGetString(root, "message") ?? TryGetString(root, "body") ?? string.Empty;
                    var severityStr = TryGetString(root, "severity");
                    var nType = string.Equals(severityStr, "critical", StringComparison.OrdinalIgnoreCase)
                        ? NotificationType.Critical
                        : NotificationType.Warning;
                    var activeUsers = await _notifications.ListActiveUsersAsync(ct);
                    foreach (var u in activeUsers)
                    {
                        await ProcessTriggerAsync(new NotificationTriggerEvent(
                            announcementId,
                            eventType,
                            u.Id,
                            "announcement.published",
                            nType,
                            "/dashboard",
                            null,
                            new Dictionary<string, string>
                            {
                                ["title"] = title,
                                ["message"] = message
                            }), ct);
                    }
                    break;
                }
            }
        }
        catch
        {
            // A failed notification handler must never break the main workflow
        }
    }

    public async Task<int> RetryPendingNotificationsAsync(CancellationToken ct = default)
    {
        var pending = await _notifications.ListPendingForRetryAsync(_maxAttempts, ct);
        if (pending.Count == 0) return 0;

        var retried = 0;
        foreach (var n in pending)
        {
            var user = await _users.GetByIdAsync(n.RecipientUserId, ct);
            if (user == null || !user.IsActive)
            {
                n.Status = NotificationStatus.Skipped;
                n.LastError = "Recipient inactive or missing.";
                await _notifications.UpdateAsync(n, ct);
                continue;
            }

            var household = await _notifications.GetHouseholdByUserIdAsync(user.Id, ct);
            await DispatchWithResilienceAsync(n, user, household, ct);
            retried++;
        }

        await _uow.SaveChangesAsync(ct);
        return retried;
    }

    public async Task<PagedResult<EmergencyAnnouncementDto>> ListAnnouncementsAsync(AnnouncementFilterQuery query, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var all = await _announcements.ListAsync(ct);

        IEnumerable<EmergencyAnnouncement> filtered = all;
        if (query.CrisisEventId.HasValue)
            filtered = filtered.Where(a => a.CrisisEventId == query.CrisisEventId.Value);
        if (query.PublishedOnly == true)
            filtered = filtered.Where(a => a.PublishedAtUtc.HasValue);
        if (query.Severity.HasValue)
            filtered = filtered.Where(a => a.Severity == query.Severity.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(a =>
                a.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Message.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var desc = !string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<EmergencyAnnouncement> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "severity" => desc ? filtered.OrderByDescending(a => a.Severity) : filtered.OrderBy(a => a.Severity),
            _ => desc ? filtered.OrderByDescending(a => a.PublishedAtUtc ?? DateTime.MaxValue) : filtered.OrderBy(a => a.PublishedAtUtc ?? DateTime.MinValue)
        };

        var list = sorted.ToList();
        var items = list.Skip((p - 1) * ps).Take(ps).Select(MapAnnouncement).ToList();
        return new PagedResult<EmergencyAnnouncementDto>(items, list.Count, p, ps);
    }

    public async Task<EmergencyAnnouncementDto> GetAnnouncementByIdAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _announcements.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Emergency announcement not found.");
        return MapAnnouncement(entity);
    }

    public async Task<EmergencyAnnouncementDto> CreateAnnouncementAsync(Guid actorId, CreateAnnouncementRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.SystemAdmin);
        _ = await _adminRepo.GetCrisisByIdAsync(req.CrisisEventId, ct)
            ?? throw new AppException(404, "Crisis event not found.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var announcement = new EmergencyAnnouncement
            {
                CrisisEventId = req.CrisisEventId,
                OperationalAreaId = req.OperationalAreaId,
                Title = req.Title.Trim(),
                Message = req.Message.Trim(),
                Languages = req.Languages.Trim(),
                Severity = req.Severity,
                CreatedByUserId = actor.Id
            };

            await _announcements.AddAsync(announcement, innerCt);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ANNOUNCEMENT_CREATED", "EmergencyAnnouncement", announcement.Id.ToString(),
                $"Created draft emergency announcement '{announcement.Title}'.",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            return MapAnnouncement(announcement);
        }, ct);
    }

    public async Task<EmergencyAnnouncementDto> UpdateAnnouncementAsync(Guid actorId, Guid id, UpdateAnnouncementRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.SystemAdmin);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var announcement = await _announcements.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Emergency announcement not found.");

            if (announcement.PublishedAtUtc.HasValue)
                throw new AppException(409, "Cannot edit an announcement that has already been published.");

            announcement.OperationalAreaId = req.OperationalAreaId;
            announcement.Title = req.Title.Trim();
            announcement.Message = req.Message.Trim();
            announcement.Languages = req.Languages.Trim();
            announcement.Severity = req.Severity;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ANNOUNCEMENT_UPDATED", "EmergencyAnnouncement", announcement.Id.ToString(),
                $"Updated draft emergency announcement '{announcement.Title}'.",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            return MapAnnouncement(announcement);
        }, ct);
    }

    public async Task DeleteAnnouncementAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.SystemAdmin);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var announcement = await _announcements.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Emergency announcement not found.");

            if (announcement.PublishedAtUtc.HasValue)
                throw new AppException(409, "Cannot delete a published emergency announcement.");

            _announcements.Remove(announcement);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ANNOUNCEMENT_DELETED", "EmergencyAnnouncement", announcement.Id.ToString(),
                $"Deleted draft announcement '{announcement.Title}'.",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<EmergencyAnnouncementDto> PublishAnnouncementAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        // Critical governance rule: publishing requires EmergencyCoordinator approval
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator);

        var published = await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var announcement = await _announcements.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Emergency announcement not found.");

            if (announcement.PublishedAtUtc.HasValue)
                throw new AppException(409, "Emergency announcement has already been published.");

            var now = DateTime.UtcNow;
            announcement.ApprovedByUserId = actor.Id;
            announcement.PublishedAtUtc = now;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ANNOUNCEMENT_PUBLISHED", "EmergencyAnnouncement", announcement.Id.ToString(),
                $"EmergencyCoordinator approved and published '{announcement.Title}' ({announcement.Severity}).",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new AnnouncementPublishedEvent(
                    announcement.Id,
                    announcement.CrisisEventId,
                    announcement.OperationalAreaId,
                    announcement.Title,
                    announcement.Message,
                    announcement.Severity,
                    announcement.Languages,
                    now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return announcement;
        }, ct);

        // Best-effort notification fan-out (never fails main publish workflow)
        var activeUsers = await _notifications.ListActiveUsersAsync(ct);
        var nType = published.Severity == Severity.Critical ? NotificationType.Critical : NotificationType.Warning;
        foreach (var u in activeUsers)
        {
            try
            {
                await ProcessTriggerAsync(new NotificationTriggerEvent(
                    published.Id,
                    "AnnouncementPublished",
                    u.Id,
                    "announcement.published",
                    nType,
                    "/communications",
                    null,
                    new Dictionary<string, string>
                    {
                        ["title"] = published.Title,
                        ["message"] = published.Message
                    }), ct);
            }
            catch
            {
                // Individual user notification failure must not abort announcement publishing
            }
        }

        return MapAnnouncement(published);
    }

    public async Task<PagedResult<CommunicationDto>> ListCommunicationsAsync(CommunicationFilterQuery query, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var all = await _communications.ListBatchesAsync(ct);

        IEnumerable<CommunicationBatch> filtered = all;
        if (query.CrisisEventId.HasValue)
            filtered = filtered.Where(c => c.CrisisEventId == query.CrisisEventId.Value);
        if (query.Type.HasValue)
            filtered = filtered.Where(c => c.Type == query.Type.Value);
        if (query.Status.HasValue)
            filtered = filtered.Where(c => c.Status == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(c =>
                c.Subject.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.Body.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var desc = !string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<CommunicationBatch> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "recipients" => desc ? filtered.OrderByDescending(c => c.RecipientCount) : filtered.OrderBy(c => c.RecipientCount),
            _ => desc ? filtered.OrderByDescending(c => c.CreatedAtUtc) : filtered.OrderBy(c => c.CreatedAtUtc)
        };

        var list = sorted.ToList();
        var items = list.Skip((p - 1) * ps).Take(ps).Select(MapCommunication).ToList();
        return new PagedResult<CommunicationDto>(items, list.Count, p, ps);
    }

    public async Task<IReadOnlyList<CommunicationTemplateDto>> ListTemplatesAsync(string? language = null, CancellationToken ct = default)
    {
        var templates = await _communications.ListTemplatesAsync(ct);
        IEnumerable<CommunicationTemplate> q = templates;
        if (!string.IsNullOrWhiteSpace(language))
            q = q.Where(t => string.Equals(t.Language, language.Trim(), StringComparison.OrdinalIgnoreCase));

        return q.Select(t =>
        {
            var vars = Array.Empty<string>();
            try
            {
                vars = JsonSerializer.Deserialize<string[]>(t.VariablesJson, JsonOptions) ?? Array.Empty<string>();
            }
            catch
            {
                vars = Array.Empty<string>();
            }
            return new CommunicationTemplateDto(t.Id, t.Name, t.Type, t.Subject, t.Body, t.Language, vars);
        }).ToList();
    }

    public async Task<IReadOnlyList<CommunicationDto>> BroadcastAsync(
        Guid actorId,
        BroadcastCommunicationRequest req,
        string? idempotencyKey,
        string? ip,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new AppException(400, "Idempotency-Key header is required.");

        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator);
        var channels = req.Channels ?? [CommunicationType.Sms];
        var eventId = DeriveDeterministicGuid($"broadcast:{idempotencyKey.Trim()}");
        var activeUsers = await _notifications.ListActiveUsersAsync(ct);
        var nType = req.Severity == Severity.Critical ? NotificationType.Critical : NotificationType.Warning;

        var results = new List<CommunicationDto>();
        var now = DateTime.UtcNow;

        foreach (var chType in channels.Distinct())
        {
            var notifChannel = chType switch
            {
                CommunicationType.Email => NotificationChannel.Email,
                CommunicationType.Sms => NotificationChannel.Sms,
                _ => NotificationChannel.InApp
            };

            var delivered = 0;
            var failed = 0;
            var suppressed = false;

            foreach (var user in activeUsers)
            {
                var outcomes = await ProcessTriggerAsync(new NotificationTriggerEvent(
                    eventId,
                    "AnnouncementPublished",
                    user.Id,
                    "announcement.published",
                    nType,
                    "/communications",
                    req.Language,
                    new Dictionary<string, string>
                    {
                        ["title"] = req.Subject,
                        ["message"] = req.Body
                    },
                    [notifChannel]), ct);

                foreach (var o in outcomes)
                {
                    if (o.Status == NotificationStatus.Sent) delivered++;
                    else if (o.Status == NotificationStatus.Failed) failed++;
                    else if (o.Status == NotificationStatus.Skipped) suppressed = true;
                }
            }

            var batchStatus = delivered > 0
                ? CommunicationStatus.Sent
                : (suppressed ? CommunicationStatus.Sent : (failed > 0 ? CommunicationStatus.Failed : CommunicationStatus.Sent));

            var batch = await _uow.ExecuteInTransactionAsync(async innerCt =>
            {
                var entity = new CommunicationBatch
                {
                    Type = chType,
                    Subject = req.Subject.Trim(),
                    Body = req.Body.Trim(),
                    RecipientCount = activeUsers.Count,
                    DeliveredCount = delivered,
                    FailedCount = failed,
                    IsDuplicateSuppressed = suppressed,
                    TemplateId = req.TemplateId,
                    Language = NotificationTemplateService.NormalizeLanguage(req.Language),
                    Status = batchStatus,
                    CrisisEventId = req.CrisisEventId,
                    SentAtUtc = now,
                    CreatedAtUtc = now
                };

                await _communications.AddBatchAsync(entity, innerCt);
                await _audit.RecordAsync(
                    actor.Id, actor.FullName, actor.Role.ToString(),
                    suppressed ? "COMMUNICATION_DUPLICATE_SUPPRESSED" : "COMMUNICATION_BROADCASTED",
                    "CommunicationBatch", entity.Id.ToString(),
                    $"Broadcast '{entity.Subject}' on {entity.Type}: delivered={delivered}, failed={failed}, duplicateSuppressed={suppressed}.",
                    ip: ip, ct: innerCt);

                await _events.PublishAsync(
                    new CommunicationBroadcastedEvent(entity.Id, entity.Type, entity.Subject, entity.Language, entity.CrisisEventId, now),
                    innerCt);

                await _uow.SaveChangesAsync(innerCt);
                return entity;
            }, ct);

            results.Add(MapCommunication(batch));
        }

        return results;
    }

    private async Task<NotificationDispatchOutcome> DispatchWithResilienceAsync(
        Notification entity,
        User user,
        HouseholdProfile? household,
        CancellationToken ct)
    {
        if (_circuitBreaker.IsOpen(entity.Channel))
        {
            entity.AttemptCount++;
            entity.Status = NotificationStatus.Failed;
            entity.LastError = $"Circuit breaker open for {entity.Channel} channel until {_circuitBreaker.GetOpenUntilUtc(entity.Channel):O}.";
            await _notifications.UpdateAsync(entity, ct);
            await _uow.SaveChangesAsync(ct);
            return new NotificationDispatchOutcome(entity.Id, entity.Channel, entity.Status, entity.AttemptCount, entity.LastError);
        }

        var channelHandler = _channelFactory.GetChannel(entity.Channel);
        var request = new NotificationDispatchRequest(
            entity.Id,
            user.Id,
            user.Email,
            user.Phone ?? household?.Phone,
            entity.Subject,
            entity.Body,
            entity.Language,
            entity.Severity,
            entity.ActionUrl);

        for (var attempt = 1; attempt <= _maxAttempts; attempt++)
        {
            entity.AttemptCount++;
            try
            {
                var res = await channelHandler.SendAsync(request, ct);
                if (res.Succeeded)
                {
                    _circuitBreaker.RecordSuccess(entity.Channel);
                    entity.Status = NotificationStatus.Sent;
                    entity.SentAtUtc = DateTime.UtcNow;
                    entity.ExternalMessageId = res.ExternalMessageId;
                    entity.LastError = null;

                    await _notifications.UpdateAsync(entity, ct);
                    await _events.PublishAsync(
                        new NotificationCreatedEvent(entity.Id, entity.RecipientUserId, entity.Severity, entity.Subject, DateTime.UtcNow),
                        ct);
                    await _uow.SaveChangesAsync(ct);

                    return new NotificationDispatchOutcome(entity.Id, entity.Channel, entity.Status, entity.AttemptCount, null);
                }

                entity.LastError = res.ErrorMessage ?? "Channel delivery returned failure.";
                _circuitBreaker.RecordFailure(entity.Channel);
            }
            catch (Exception ex)
            {
                entity.LastError = ex.Message;
                _circuitBreaker.RecordFailure(entity.Channel);
            }

            if (attempt < _maxAttempts && !_circuitBreaker.IsOpen(entity.Channel))
            {
                var delay = _backoffDelay(attempt);
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, ct);
            }
            else
            {
                break;
            }
        }

        // Dead-lettered after N attempts or circuit open; never throw to caller
        entity.Status = NotificationStatus.Failed;
        await _notifications.UpdateAsync(entity, ct);
        await _audit.RecordAsync(
            null, "NotificationDispatcher", "System",
            "NOTIFICATION_DEAD_LETTERED", "Notification", entity.Id.ToString(),
            $"Notification dead-lettered after {entity.AttemptCount} attempts on {entity.Channel}: {entity.LastError}",
            ct: ct);
        await _uow.SaveChangesAsync(ct);

        return new NotificationDispatchOutcome(entity.Id, entity.Channel, entity.Status, entity.AttemptCount, entity.LastError);
    }

    private static Guid DeriveDeterministicGuid(string seed)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        return new Guid(bytes.AsSpan(0, 16));
    }

    private static Guid? TryGetGuid(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String &&
            Guid.TryParse(prop.GetString(), out var g))
            return g;
        return null;
    }

    private static string? TryGetString(JsonElement root, string name)
        => root.TryGetProperty(name, out var prop) ? prop.ToString() : null;

    private static AppNotificationDto MapNotification(Notification n) =>
        new(
            n.Id,
            n.Severity,
            n.Subject,
            n.Body,
            n.ReadAtUtc.HasValue,
            n.ActionUrl,
            n.CreatedAtUtc,
            n.Channel,
            n.Status,
            n.Language,
            n.AttemptCount);

    private static EmergencyAnnouncementDto MapAnnouncement(EmergencyAnnouncement a) =>
        new(
            a.Id, a.CrisisEventId, a.OperationalAreaId, a.Title, a.Message,
            a.Languages, a.Severity, a.CreatedByUserId, a.ApprovedByUserId,
            a.PublishedAtUtc, a.PublishedAtUtc.HasValue);

    private static CommunicationDto MapCommunication(CommunicationBatch b) =>
        new(
            b.Id, b.Type, b.Subject, b.Body, b.RecipientCount, b.SentAtUtc,
            b.Status, b.DeliveredCount, b.FailedCount, b.IsDuplicateSuppressed,
            b.TemplateId, b.Language, b.CrisisEventId);
}
