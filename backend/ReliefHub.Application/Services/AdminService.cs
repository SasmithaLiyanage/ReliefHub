using System.Text;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Admin;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

/// <summary>
/// Application service providing system audit querying, live system health checks,
/// crisis event lifecycle/declaration, and organisation management.
/// </summary>
public class AdminService : IAdminService
{
    private readonly IAdminRepository _adminRepo;
    private readonly INotificationRepository _notificationRepo;
    private readonly INotificationChannelFactory _channelFactory;
    private readonly IUserRepository _users;
    private readonly IAuditService _audit;
    private readonly IDomainEventPublisher _events;
    private readonly IUnitOfWork _uow;
    private readonly IAiProvider? _aiProvider;
    private readonly IMapService? _mapService;
    private readonly IAiDiagnosticsService? _aiDiagnostics;
    private readonly IAiRuntimeConfig? _aiRuntimeConfig;

    public AdminService(
        IAdminRepository adminRepo,
        INotificationRepository notificationRepo,
        INotificationChannelFactory channelFactory,
        IUserRepository users,
        IAuditService audit,
        IDomainEventPublisher events,
        IUnitOfWork uow,
        IAiProvider? aiProvider = null,
        IMapService? mapService = null,
        IAiDiagnosticsService? aiDiagnostics = null,
        IAiRuntimeConfig? aiRuntimeConfig = null)
    {
        _adminRepo = adminRepo;
        _notificationRepo = notificationRepo;
        _channelFactory = channelFactory;
        _users = users;
        _audit = audit;
        _events = events;
        _uow = uow;
        _aiProvider = aiProvider;
        _mapService = mapService;
        _aiDiagnostics = aiDiagnostics;
        _aiRuntimeConfig = aiRuntimeConfig;
    }

    public async Task<PagedResult<AdminAuditEventDto>> ListAuditEventsAsync(AuditFilterQuery query, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var normalized = query with { Page = p, PageSize = ps };
        var (items, total) = await _adminRepo.ListAuditEventsAsync(normalized, ct);

        var dtos = items.Select(a => new AdminAuditEventDto(
            a.Id,
            a.ActorUserId,
            a.ActorName ?? "System",
            ToSnakeCase(a.ActorRole ?? "system"),
            a.Action,
            a.EntityType,
            a.EntityId,
            a.Details,
            a.TimestampUtc,
            a.IpAddress,
            a.IsAiRelated,
            a.OriginalValue,
            a.NewValue)).ToList();

        return new PagedResult<AdminAuditEventDto>(dtos, total, p, ps);
    }

    public async Task<IReadOnlyList<SystemServiceDto>> GetSystemHealthAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var services = new List<SystemServiceDto>();

        var (dbHealthy, dbLatencyMs, outboxPending, outboxFailed, outboxFailures) = await _adminRepo.GetHealthSnapshotAsync(ct);
        var notificationFailures = await _notificationRepo.ListFailedAsync(10, ct);

        services.Add(new SystemServiceDto(
            "svc-db",
            "Database (SQL Server)",
            dbHealthy ? "operational" : "down",
            now,
            dbLatencyMs,
            dbHealthy ? null : "Database connectivity check failed."));

        var recentFailures = outboxFailures
            .Select(f => new SystemFailureSummaryDto(f.Id, f.Type, f.AttemptCount, f.LastError, f.OccurredAtUtc))
            .Concat(notificationFailures.Select(n => new SystemFailureSummaryDto(n.Id, $"Notification:{n.Channel}", n.AttemptCount, n.LastError, n.CreatedAtUtc)))
            .OrderByDescending(x => x.OccurredAtUtc)
            .Take(10)
            .ToList();

        var outboxStatus = !dbHealthy
            ? "down"
            : (outboxFailed > 0 || outboxPending > 50 ? "degraded" : "operational");

        services.Add(new SystemServiceDto(
            "svc-outbox",
            "Transactional Outbox & Worker",
            outboxStatus,
            now,
            dbLatencyMs,
            outboxStatus == "operational" ? null : $"Backlog={outboxPending}, Failed={outboxFailed}",
            outboxPending,
            recentFailures));

        var aiSnap = _aiDiagnostics?.GetSnapshot();
        var geminiOpts = _aiRuntimeConfig?.Options;
        bool geminiEnabled = geminiOpts?.Enabled ?? true;
        bool apiKeyPresent = _aiRuntimeConfig?.ApiKeyPresent ?? false;
        string aiModel = string.IsNullOrWhiteSpace(geminiOpts?.Model) ? "gemini-3.8-flash" : geminiOpts!.Model;

        string aiStatus;
        string? aiMessage = null;
        if (_aiProvider == null)
        {
            aiStatus = "degraded";
            aiMessage = "AI provider not registered; rule fallback active.";
        }
        else if (!geminiEnabled)
        {
            aiStatus = "degraded";
            aiMessage = $"Gemini disabled (Gemini:Enabled=false, model={aiModel}); rule fallback active.";
        }
        else if (_aiRuntimeConfig != null && !apiKeyPresent)
        {
            aiStatus = "degraded";
            aiMessage = $"Gemini:ApiKey not set (model={aiModel}); rule fallback active.";
        }
        else if (aiSnap?.LastErrorUtc != null && (aiSnap.LastSuccessUtc == null || aiSnap.LastErrorUtc > aiSnap.LastSuccessUtc))
        {
            aiStatus = "degraded";
            aiMessage = $"Last Gemini error ({aiModel}): {aiSnap.LastErrorMessage ?? "call failed"}; fallbacks last hour: {aiSnap.FallbackCountLastHour}/{aiSnap.CallsLastHour}.";
        }
        else
        {
            aiStatus = "operational";
            if (aiSnap != null && aiSnap.CallsLastHour > 0)
            {
                aiMessage = $"Model: {aiModel} · Calls (1h): {aiSnap.CallsLastHour}, Fallbacks: {aiSnap.FallbackCountLastHour}";
            }
        }

        services.Add(new SystemServiceDto(
            "svc-ai",
            "AI Service (Google Gemini)",
            aiStatus,
            now,
            aiSnap != null && aiSnap.CallsLastHour > 0 ? (int)Math.Round(aiSnap.AverageLatencyMs) : null,
            aiMessage));

        services.Add(new SystemServiceDto(
            "svc-maps",
            "GIS & Routing Service",
            _mapService != null ? "operational" : "degraded",
            now,
            40,
            _mapService != null ? null : "External map service unconfigured; Haversine fallback active."));

        foreach (var ch in _channelFactory.GetAllChannels())
        {
            var health = ch.GetHealth();
            services.Add(new SystemServiceDto(
                health.ServiceId,
                health.ServiceName,
                health.Status,
                now,
                health.ResponseTimeMs,
                health.FallbackMessage));
        }

        return services;
    }

    public async Task<PagedResult<CrisisEventDto>> ListCrisisEventsAsync(CrisisFilterQuery query, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var crises = await _adminRepo.ListCrisesAsync(ct);
        var areas = (await _adminRepo.ListOperationalAreasAsync(ct))
            .GroupBy(a => a.CrisisEventId)
            .ToDictionary(g => g.Key, g => g.First());
        var requestTotals = await _adminRepo.GetRequestTotalsByCrisisAsync(ct);

        IEnumerable<CrisisEvent> filtered = crises;
        if (query.Active == true)
            filtered = filtered.Where(c => c.Status == CrisisStatus.Active);
        else if (query.Active == false)
            filtered = filtered.Where(c => c.Status != CrisisStatus.Active);

        if (query.Type.HasValue)
            filtered = filtered.Where(c => c.Type == query.Type.Value);
        if (query.Status.HasValue)
            filtered = filtered.Where(c => c.Status == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(c =>
                c.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (c.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (c.District?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var desc = !string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<CrisisEvent> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "name" => desc ? filtered.OrderByDescending(c => c.Name) : filtered.OrderBy(c => c.Name),
            "affectedpopulation" => desc ? filtered.OrderByDescending(c => c.AffectedPopulation) : filtered.OrderBy(c => c.AffectedPopulation),
            _ => desc ? filtered.OrderByDescending(c => c.StartedAtUtc) : filtered.OrderBy(c => c.StartedAtUtc)
        };

        var list = sorted.ToList();
        var items = list.Skip((p - 1) * ps).Take(ps).Select(c =>
        {
            areas.TryGetValue(c.Id, out var area);
            requestTotals.TryGetValue(c.Id, out var totals);
            return MapCrisis(c, area, totals.Total, totals.Resolved);
        }).ToList();

        return new PagedResult<CrisisEventDto>(items, list.Count, p, ps);
    }

    public async Task<CrisisEventDto> GetCrisisEventByIdAsync(Guid id, CancellationToken ct = default)
    {
        var crisis = await _adminRepo.GetCrisisByIdAsync(id, ct)
            ?? throw new AppException(404, "Crisis event not found.");
        var area = (await _adminRepo.ListOperationalAreasAsync(ct)).FirstOrDefault(a => a.CrisisEventId == id);
        var totals = await _adminRepo.GetRequestTotalsByCrisisAsync(ct);
        totals.TryGetValue(id, out var t);
        return MapCrisis(crisis, area, t.Total, t.Resolved);
    }

    public async Task<CrisisEventDto> CreateCrisisEventAsync(Guid actorId, CreateCrisisEventRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.SystemAdmin);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var now = DateTime.UtcNow;
            // Only EmergencyCoordinator declares directly active; SystemAdmin creates as Planned unless coordinator declares
            var initialStatus = actor.Role == UserRole.EmergencyCoordinator ? CrisisStatus.Active : CrisisStatus.Planned;

            var crisis = new CrisisEvent
            {
                Name = req.Name.Trim(),
                Type = req.Type,
                Severity = req.Severity,
                Status = initialStatus,
                Description = req.Description?.Trim(),
                AffectedPopulation = req.AffectedPopulation,
                Latitude = req.Location?.Lat ?? 6.9271m,
                Longitude = req.Location?.Lng ?? 79.8612m,
                District = req.Location?.District ?? "Colombo",
                Province = req.Location?.Province ?? "Western",
                StartedAtUtc = req.StartDate ?? now,
                CreatedByUserId = actor.Id,
                CreatedAtUtc = now
            };

            await _adminRepo.AddCrisisAsync(crisis, innerCt);

            OperationalArea? area = null;
            if (req.OperationalArea != null)
            {
                area = new OperationalArea
                {
                    CrisisEventId = crisis.Id,
                    Name = req.OperationalArea.Name.Trim(),
                    Country = "Sri Lanka",
                    CenterLatitude = req.OperationalArea.CenterLatitude,
                    CenterLongitude = req.OperationalArea.CenterLongitude,
                    RadiusKm = req.OperationalArea.RadiusKm
                };
                await _adminRepo.AddOperationalAreaAsync(area, innerCt);
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CRISIS_EVENT_CREATED", "CrisisEvent", crisis.Id.ToString(),
                $"Created crisis '{crisis.Name}' ({crisis.Type}, Status={crisis.Status}).",
                ip: ip, ct: innerCt);

            if (crisis.Status == CrisisStatus.Active)
            {
                await _events.PublishAsync(
                    new CrisisDeclaredEvent(crisis.Id, crisis.Name, crisis.Type, crisis.Severity, now),
                    innerCt);
            }

            await _uow.SaveChangesAsync(innerCt);
            return MapCrisis(crisis, area, 0, 0);
        }, ct);
    }

    public async Task<CrisisEventDto> UpdateCrisisEventAsync(Guid actorId, Guid id, UpdateCrisisEventRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.SystemAdmin);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var crisis = await _adminRepo.GetCrisisByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Crisis event not found.");

            var prev = $"{crisis.Status}|{crisis.Severity}";
            crisis.Name = req.Name.Trim();
            crisis.Type = req.Type;
            crisis.Severity = req.Severity;
            crisis.Status = req.Status;
            crisis.Description = req.Description?.Trim();
            crisis.AffectedPopulation = req.AffectedPopulation;
            if (req.Location != null)
            {
                crisis.Latitude = req.Location.Lat;
                crisis.Longitude = req.Location.Lng;
                crisis.District = req.Location.District ?? crisis.District;
                crisis.Province = req.Location.Province ?? crisis.Province;
            }
            if (req.Status == CrisisStatus.Closed && !crisis.ClosedAtUtc.HasValue)
                crisis.ClosedAtUtc = DateTime.UtcNow;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CRISIS_EVENT_UPDATED", "CrisisEvent", crisis.Id.ToString(),
                $"Updated crisis '{crisis.Name}'.",
                originalValue: prev,
                newValue: $"{crisis.Status}|{crisis.Severity}",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            var area = (await _adminRepo.ListOperationalAreasAsync(innerCt)).FirstOrDefault(a => a.CrisisEventId == crisis.Id);
            var totals = await _adminRepo.GetRequestTotalsByCrisisAsync(innerCt);
            totals.TryGetValue(crisis.Id, out var t);
            return MapCrisis(crisis, area, t.Total, t.Resolved);
        }, ct);
    }

    public async Task<CrisisEventDto> DeclareCrisisEventAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        // Crisis declaration requires EmergencyCoordinator approval
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var crisis = await _adminRepo.GetCrisisByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Crisis event not found.");

            if (crisis.Status == CrisisStatus.Closed)
                throw new AppException(409, "Cannot declare a closed crisis event.");

            var now = DateTime.UtcNow;
            var prev = crisis.Status.ToString();
            crisis.Status = CrisisStatus.Active;
            if (crisis.StartedAtUtc == default) crisis.StartedAtUtc = now;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CRISIS_DECLARED", "CrisisEvent", crisis.Id.ToString(),
                $"EmergencyCoordinator declared active crisis '{crisis.Name}'.",
                originalValue: prev,
                newValue: CrisisStatus.Active.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new CrisisDeclaredEvent(crisis.Id, crisis.Name, crisis.Type, crisis.Severity, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            var area = (await _adminRepo.ListOperationalAreasAsync(innerCt)).FirstOrDefault(a => a.CrisisEventId == crisis.Id);
            var totals = await _adminRepo.GetRequestTotalsByCrisisAsync(innerCt);
            totals.TryGetValue(crisis.Id, out var t);
            return MapCrisis(crisis, area, t.Total, t.Resolved);
        }, ct);
    }

    public async Task<CrisisEventDto> CloseCrisisEventAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.SystemAdmin);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var crisis = await _adminRepo.GetCrisisByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Crisis event not found.");

            if (crisis.Status == CrisisStatus.Closed)
                throw new AppException(409, "Crisis event is already closed.");

            var prev = crisis.Status.ToString();
            crisis.Status = CrisisStatus.Closed;
            crisis.ClosedAtUtc = DateTime.UtcNow;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CRISIS_CLOSED", "CrisisEvent", crisis.Id.ToString(),
                $"Closed crisis '{crisis.Name}'.",
                originalValue: prev,
                newValue: CrisisStatus.Closed.ToString(),
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            var area = (await _adminRepo.ListOperationalAreasAsync(innerCt)).FirstOrDefault(a => a.CrisisEventId == crisis.Id);
            var totals = await _adminRepo.GetRequestTotalsByCrisisAsync(innerCt);
            totals.TryGetValue(crisis.Id, out var t);
            return MapCrisis(crisis, area, t.Total, t.Resolved);
        }, ct);
    }

    public async Task DeleteCrisisEventAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.SystemAdmin);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var crisis = await _adminRepo.GetCrisisByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Crisis event not found.");

            if (await _adminRepo.CrisisHasDependenciesAsync(id, innerCt))
                throw new AppException(409, "Cannot delete crisis event with linked requests, shelters, or campaigns.");

            _adminRepo.RemoveCrisis(crisis);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CRISIS_DELETED", "CrisisEvent", crisis.Id.ToString(),
                $"Deleted crisis event '{crisis.Name}'.",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<PagedResult<OrganisationDto>> ListOrganisationsAsync(OrganisationFilterQuery query, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var all = await _adminRepo.ListOrganisationsAsync(ct);

        IEnumerable<Organisation> filtered = all;
        if (query.Type.HasValue)
            filtered = filtered.Where(o => o.Type == query.Type.Value);
        if (query.IsActive.HasValue)
            filtered = filtered.Where(o => o.IsActive == query.IsActive.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(o =>
                o.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (o.ContactPerson?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (o.ContactEmail?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var desc = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<Organisation> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "membercount" => desc ? filtered.OrderByDescending(o => o.MemberCount) : filtered.OrderBy(o => o.MemberCount),
            "createdat" => desc ? filtered.OrderByDescending(o => o.CreatedAtUtc) : filtered.OrderBy(o => o.CreatedAtUtc),
            _ => desc ? filtered.OrderByDescending(o => o.Name) : filtered.OrderBy(o => o.Name)
        };

        var list = sorted.ToList();
        var items = list.Skip((p - 1) * ps).Take(ps).Select(MapOrganisation).ToList();
        return new PagedResult<OrganisationDto>(items, list.Count, p, ps);
    }

    public async Task<OrganisationDto> GetOrganisationByIdAsync(Guid id, CancellationToken ct = default)
    {
        var org = await _adminRepo.GetOrganisationByIdAsync(id, ct)
            ?? throw new AppException(404, "Organisation not found.");
        return MapOrganisation(org);
    }

    public async Task<OrganisationDto> CreateOrganisationAsync(Guid actorId, CreateOrganisationRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.PartnerOfficer, UserRole.SystemAdmin);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var org = new Organisation
            {
                Name = req.Name.Trim(),
                Type = req.Type,
                ContactPerson = req.ContactPerson?.Trim(),
                ContactEmail = req.ContactEmail?.Trim(),
                ContactPhone = req.ContactPhone?.Trim(),
                Latitude = req.Location?.Lat ?? 6.9271m,
                Longitude = req.Location?.Lng ?? 79.8612m,
                MemberCount = req.MemberCount,
                Country = req.Country?.Trim() ?? "Sri Lanka",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            await _adminRepo.AddOrganisationAsync(org, innerCt);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ORGANISATION_CREATED", "Organisation", org.Id.ToString(),
                $"Created organisation '{org.Name}' ({org.Type}).",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            return MapOrganisation(org);
        }, ct);
    }

    public async Task<OrganisationDto> UpdateOrganisationAsync(Guid actorId, Guid id, UpdateOrganisationRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.PartnerOfficer, UserRole.SystemAdmin);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var org = await _adminRepo.GetOrganisationByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Organisation not found.");

            var prev = $"{org.Name}|{org.Type}|{org.IsActive}";
            org.Name = req.Name.Trim();
            org.Type = req.Type;
            org.ContactPerson = req.ContactPerson?.Trim();
            org.ContactEmail = req.ContactEmail?.Trim();
            org.ContactPhone = req.ContactPhone?.Trim();
            if (req.Location != null)
            {
                org.Latitude = req.Location.Lat;
                org.Longitude = req.Location.Lng;
            }
            org.IsActive = req.IsActive;
            org.MemberCount = req.MemberCount;
            org.Country = req.Country?.Trim() ?? org.Country;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ORGANISATION_UPDATED", "Organisation", org.Id.ToString(),
                $"Updated organisation '{org.Name}'.",
                originalValue: prev,
                newValue: $"{org.Name}|{org.Type}|{org.IsActive}",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            return MapOrganisation(org);
        }, ct);
    }

    public async Task DeleteOrganisationAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator, UserRole.PartnerOfficer, UserRole.SystemAdmin);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var org = await _adminRepo.GetOrganisationByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Organisation not found.");

            if (await _adminRepo.OrganisationHasDependenciesAsync(id, innerCt))
                throw new AppException(409, "Cannot delete organisation referenced by users, shelters, warehouses, or partner requests.");

            _adminRepo.RemoveOrganisation(org);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ORGANISATION_DELETED", "Organisation", org.Id.ToString(),
                $"Deleted organisation '{org.Name}'.",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    private static CrisisEventDto MapCrisis(CrisisEvent c, OperationalArea? area, int totalRequests, int resolvedRequests)
    {
        var loc = new GeoLocationDto(
            c.Latitude ?? 6.9271m,
            c.Longitude ?? 79.8612m,
            c.District,
            c.District,
            c.Province);

        var opArea = area != null
            ? new CrisisOperationalAreaDto(
                "circle",
                new GeoLocationDto(area.CenterLatitude, area.CenterLongitude, area.Name, c.District, c.Province),
                area.RadiusKm)
            : new CrisisOperationalAreaDto("circle", loc, 15m);

        return new CrisisEventDto(
            c.Id,
            c.Name,
            c.Type,
            c.Severity,
            c.Status,
            c.Description ?? string.Empty,
            loc,
            opArea,
            c.StartedAtUtc,
            c.ClosedAtUtc,
            c.Status == CrisisStatus.Active,
            c.AffectedPopulation,
            totalRequests,
            resolvedRequests);
    }

    private static OrganisationDto MapOrganisation(Organisation o) =>
        new(
            o.Id,
            o.Name,
            o.Type,
            o.ContactPerson ?? string.Empty,
            o.ContactEmail ?? string.Empty,
            o.ContactPhone ?? string.Empty,
            new GeoLocationDto(o.Latitude ?? 6.9271m, o.Longitude ?? 79.8612m, o.Country, null, null),
            o.IsActive,
            o.MemberCount,
            o.Country);

    private static string ToSnakeCase(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var sb = new StringBuilder();
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (char.IsUpper(c) && i > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
