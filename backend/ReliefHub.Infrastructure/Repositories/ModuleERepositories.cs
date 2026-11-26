using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.DTOs.Admin;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Repositories;

/// <summary>Repository pattern: EF Core implementation of <see cref="IDonorRepository"/>.</summary>
public class DonorRepository : IDonorRepository
{
    private readonly AppDbContext _db;
    public DonorRepository(AppDbContext db) => _db = db;

    public Task<Donor?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Donors.FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<Donor?> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        => _db.Donors.FirstOrDefaultAsync(d => d.UserId == userId, ct);

    public async Task<IReadOnlyList<Donor>> ListAsync(CancellationToken ct = default)
        => await _db.Donors.AsNoTracking().OrderBy(d => d.DisplayName).ToListAsync(ct);

    public async Task AddAsync(Donor donor, CancellationToken ct = default)
        => await _db.Donors.AddAsync(donor, ct);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="ICampaignRepository"/>.</summary>
public class CampaignRepository : ICampaignRepository
{
    private readonly AppDbContext _db;
    public CampaignRepository(AppDbContext db) => _db = db;

    public Task<Campaign?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Campaigns.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Campaign>> ListAsync(CancellationToken ct = default)
        => await _db.Campaigns.AsNoTracking().OrderByDescending(c => c.StartsAtUtc).ToListAsync(ct);

    public async Task AddAsync(Campaign campaign, CancellationToken ct = default)
        => await _db.Campaigns.AddAsync(campaign, ct);

    public void Remove(Campaign campaign) => _db.Campaigns.Remove(campaign);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="IDonationRepository"/>.</summary>
public class DonationRepository : IDonationRepository
{
    private readonly AppDbContext _db;
    public DonationRepository(AppDbContext db) => _db = db;

    public Task<Donation?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Donations.Include(d => d.Items).FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<Donation?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default)
        => _db.Donations.Include(d => d.Items).FirstOrDefaultAsync(d => d.IdempotencyKey == idempotencyKey, ct);

    public async Task<IReadOnlyList<Donation>> ListAsync(CancellationToken ct = default)
        => await _db.Donations.Include(d => d.Items).AsNoTracking().OrderByDescending(d => d.CreatedAtUtc).ToListAsync(ct);

    public async Task AddAsync(Donation donation, CancellationToken ct = default)
        => await _db.Donations.AddAsync(donation, ct);

    public Task<int> CountRecentByDonorAsync(Guid donorId, DateTime sinceUtc, CancellationToken ct = default)
        => _db.Donations.CountAsync(d => d.DonorId == donorId && d.CreatedAtUtc >= sinceUtc, ct);

    public async Task<IReadOnlyList<DonationAllocation>> ListAllocationsAsync(Guid? donationId = null, Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.DonationAllocations.AsNoTracking();
        if (donationId.HasValue) q = q.Where(a => a.DonationId == donationId.Value);
        if (crisisEventId.HasValue) q = q.Where(a => a.CrisisEventId == crisisEventId.Value);
        return await q.OrderByDescending(a => a.AllocatedAtUtc).ToListAsync(ct);
    }

    public async Task<decimal> GetTotalAllocatedForDonationAsync(Guid donationId, CancellationToken ct = default)
        => await _db.DonationAllocations.Where(a => a.DonationId == donationId).SumAsync(a => (decimal?)a.Amount, ct) ?? 0m;

    public async Task<decimal> GetTotalAllocatedForCampaignAsync(Guid campaignId, CancellationToken ct = default)
    {
        var donationIds = _db.Donations.Where(d => d.CampaignId == campaignId).Select(d => d.Id);
        return await _db.DonationAllocations
            .Where(a => donationIds.Contains(a.DonationId))
            .SumAsync(a => (decimal?)a.Amount, ct) ?? 0m;
    }

    public async Task AddAllocationAsync(DonationAllocation allocation, CancellationToken ct = default)
        => await _db.DonationAllocations.AddAsync(allocation, ct);

    public async Task<IReadOnlyList<Expenditure>> ListExpendituresAsync(Guid? campaignId = null, CancellationToken ct = default)
    {
        var q = _db.Expenditures.AsNoTracking();
        if (campaignId.HasValue) q = q.Where(e => e.CampaignId == campaignId.Value);
        return await q.OrderByDescending(e => e.SpentAtUtc).ToListAsync(ct);
    }

    public async Task<decimal> GetTotalSpentForCampaignAsync(Guid campaignId, CancellationToken ct = default)
        => await _db.Expenditures.Where(e => e.CampaignId == campaignId).SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;

    public async Task AddExpenditureAsync(Expenditure expenditure, CancellationToken ct = default)
        => await _db.Expenditures.AddAsync(expenditure, ct);

    public Task<ResourceAllocation?> GetResourceAllocationByIdAsync(Guid resourceAllocationId, CancellationToken ct = default)
        => _db.ResourceAllocations.AsNoTracking().FirstOrDefaultAsync(r => r.Id == resourceAllocationId, ct);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="INotificationRepository"/> with unique-violation idempotency guard.</summary>
public class NotificationRepository : INotificationRepository
{
    private readonly AppDbContext _db;
    public NotificationRepository(AppDbContext db) => _db = db;

    public Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct);

    public async Task<IReadOnlyList<Notification>> ListByUserAsync(Guid userId, CancellationToken ct = default)
        => await _db.Notifications.Where(n => n.RecipientUserId == userId).OrderByDescending(n => n.CreatedAtUtc).ToListAsync(ct);

    public Task<bool> ExistsAsync(Guid eventId, Guid recipientUserId, NotificationChannel channel, CancellationToken ct = default)
        => _db.Notifications.AnyAsync(n =>
            n.EventId == eventId &&
            n.RecipientUserId == recipientUserId &&
            n.Channel == channel, ct);

    public async Task<bool> TryInsertAsync(Notification notification, CancellationToken ct = default)
    {
        await _db.Notifications.AddAsync(notification, ct);
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            _db.Entry(notification).State = EntityState.Detached;
            return false;
        }
    }

    public Task UpdateAsync(Notification notification, CancellationToken ct = default)
    {
        if (_db.Entry(notification).State == EntityState.Detached)
            _db.Notifications.Update(notification);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Notification>> ListPendingForRetryAsync(int maxAttempts, CancellationToken ct = default)
        => await _db.Notifications
            .Where(n => n.Status == NotificationStatus.Pending && n.AttemptCount < maxAttempts)
            .OrderBy(n => n.ScheduledAtUtc)
            .Take(50)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Notification>> ListFailedAsync(int maxCount = 10, CancellationToken ct = default)
        => await _db.Notifications
            .AsNoTracking()
            .Where(n => n.Status == NotificationStatus.Failed)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(maxCount)
            .ToListAsync(ct);

    public Task<HouseholdProfile?> GetHouseholdByUserIdAsync(Guid userId, CancellationToken ct = default)
        => _db.HouseholdProfiles.AsNoTracking().FirstOrDefaultAsync(h => h.UserId == userId, ct);

    public async Task<IReadOnlyList<User>> ListActiveUsersAsync(CancellationToken ct = default)
        => await _db.Users.AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync(ct);

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var msg = ex.InnerException?.Message ?? ex.Message;
        return msg.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) ||
               msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
               msg.Contains("IX_Notifications_EventId_RecipientUserId_Channel", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Repository pattern: EF Core implementation of <see cref="IAnnouncementRepository"/>.</summary>
public class AnnouncementRepository : IAnnouncementRepository
{
    private readonly AppDbContext _db;
    public AnnouncementRepository(AppDbContext db) => _db = db;

    public Task<EmergencyAnnouncement?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.EmergencyAnnouncements.FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<IReadOnlyList<EmergencyAnnouncement>> ListAsync(CancellationToken ct = default)
        => await _db.EmergencyAnnouncements.AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(EmergencyAnnouncement announcement, CancellationToken ct = default)
        => await _db.EmergencyAnnouncements.AddAsync(announcement, ct);

    public void Remove(EmergencyAnnouncement announcement) => _db.EmergencyAnnouncements.Remove(announcement);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="ICommunicationRepository"/>.</summary>
public class CommunicationRepository : ICommunicationRepository
{
    private readonly AppDbContext _db;
    public CommunicationRepository(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<CommunicationBatch>> ListBatchesAsync(CancellationToken ct = default)
        => await _db.CommunicationBatches.AsNoTracking().OrderByDescending(b => b.CreatedAtUtc).ToListAsync(ct);

    public Task<CommunicationBatch?> GetBatchByIdAsync(Guid id, CancellationToken ct = default)
        => _db.CommunicationBatches.FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task AddBatchAsync(CommunicationBatch batch, CancellationToken ct = default)
        => await _db.CommunicationBatches.AddAsync(batch, ct);

    public async Task<IReadOnlyList<CommunicationTemplate>> ListTemplatesAsync(CancellationToken ct = default)
        => await _db.CommunicationTemplates.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync(ct);

    public Task<CommunicationTemplate?> GetTemplateByIdAsync(Guid id, CancellationToken ct = default)
        => _db.CommunicationTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<CommunicationTemplate?> GetTemplateByNameAndLanguageAsync(string name, string language, CancellationToken ct = default)
        => _db.CommunicationTemplates.AsNoTracking()
            .FirstOrDefaultAsync(t => t.IsActive && t.Name == name && t.Language == language, ct);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="IAnalyticsRepository"/>.</summary>
public class AnalyticsRepository : IAnalyticsRepository
{
    private readonly AppDbContext _db;
    public AnalyticsRepository(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<AssistanceRequest>> ListRequestsAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.AssistanceRequests.AsNoTracking();
        if (crisisEventId.HasValue) q = q.Where(r => r.CrisisEventId == crisisEventId.Value);
        return await q.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<InventoryItem>> ListInventoryItemsAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.InventoryItems.AsNoTracking();
        if (crisisEventId.HasValue) q = q.Where(i => i.CrisisEventId == crisisEventId.Value);
        return await q.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ResourceType>> ListResourceTypesAsync(CancellationToken ct = default)
        => await _db.ResourceTypes.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<ResourceAllocation>> ListResourceAllocationsAsync(CancellationToken ct = default)
        => await _db.ResourceAllocations.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<Shelter>> ListSheltersAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.Shelters.AsNoTracking();
        if (crisisEventId.HasValue) q = q.Where(s => s.CrisisEventId == crisisEventId.Value);
        return await q.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AiRecommendation>> ListAiRecommendationsAsync(CancellationToken ct = default)
        => await _db.AiRecommendations.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<HumanDecision>> ListHumanDecisionsAsync(CancellationToken ct = default)
        => await _db.HumanDecisions.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<KpiSnapshot>> ListSnapshotsAsync(string? metricName = null, Guid? crisisEventId = null, DateTime? sinceUtc = null, CancellationToken ct = default)
    {
        var q = _db.KpiSnapshots.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(metricName)) q = q.Where(s => s.MetricName == metricName);
        if (crisisEventId.HasValue) q = q.Where(s => s.CrisisEventId == crisisEventId.Value);
        else q = q.Where(s => s.CrisisEventId == null);
        if (sinceUtc.HasValue) q = q.Where(s => s.CapturedAtUtc >= sinceUtc.Value);
        return await q.OrderBy(s => s.CapturedAtUtc).ToListAsync(ct);
    }

    public async Task AddSnapshotsAsync(IEnumerable<KpiSnapshot> snapshots, CancellationToken ct = default)
        => await _db.KpiSnapshots.AddRangeAsync(snapshots, ct);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="IAdminRepository"/>.</summary>
public class AdminRepository : IAdminRepository
{
    private readonly AppDbContext _db;
    public AdminRepository(AppDbContext db) => _db = db;

    public async Task<(IReadOnlyList<AuditEvent> Items, int TotalCount)> ListAuditEventsAsync(AuditFilterQuery query, CancellationToken ct = default)
    {
        var q = _db.AuditEvents.AsNoTracking();

        if (query.AiRelated.HasValue)
            q = q.Where(a => a.IsAiRelated == query.AiRelated.Value);
        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var et = query.EntityType.Trim();
            q = q.Where(a => a.EntityType == et);
        }
        if (query.UserId.HasValue)
            q = q.Where(a => a.ActorUserId == query.UserId.Value);
        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var act = query.Action.Trim();
            q = q.Where(a => a.Action.Contains(act));
        }
        if (query.From.HasValue)
            q = q.Where(a => a.TimestampUtc >= query.From.Value);
        if (query.To.HasValue)
            q = q.Where(a => a.TimestampUtc <= query.To.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(a =>
                a.Action.Contains(term) ||
                a.EntityType.Contains(term) ||
                (a.ActorName != null && a.ActorName.Contains(term)) ||
                (a.Details != null && a.Details.Contains(term)) ||
                (a.EntityId != null && a.EntityId.Contains(term)));
        }

        var total = await q.CountAsync(ct);

        var desc = !string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        q = (query.SortBy?.ToLowerInvariant()) switch
        {
            "action" => desc ? q.OrderByDescending(a => a.Action) : q.OrderBy(a => a.Action),
            "entitytype" => desc ? q.OrderByDescending(a => a.EntityType) : q.OrderBy(a => a.EntityType),
            _ => desc ? q.OrderByDescending(a => a.TimestampUtc) : q.OrderBy(a => a.TimestampUtc)
        };

        var items = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<CrisisEvent>> ListCrisesAsync(CancellationToken ct = default)
        => await _db.CrisisEvents.AsNoTracking().OrderByDescending(c => c.StartedAtUtc).ToListAsync(ct);

    public Task<CrisisEvent?> GetCrisisByIdAsync(Guid id, CancellationToken ct = default)
        => _db.CrisisEvents.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddCrisisAsync(CrisisEvent crisis, CancellationToken ct = default)
        => await _db.CrisisEvents.AddAsync(crisis, ct);

    public void RemoveCrisis(CrisisEvent crisis) => _db.CrisisEvents.Remove(crisis);

    public async Task AddOperationalAreaAsync(OperationalArea area, CancellationToken ct = default)
        => await _db.OperationalAreas.AddAsync(area, ct);

    public async Task<IReadOnlyList<OperationalArea>> ListOperationalAreasAsync(CancellationToken ct = default)
        => await _db.OperationalAreas.AsNoTracking().ToListAsync(ct);

    public async Task<bool> CrisisHasDependenciesAsync(Guid crisisEventId, CancellationToken ct = default)
    {
        return await _db.AssistanceRequests.AnyAsync(r => r.CrisisEventId == crisisEventId, ct) ||
               await _db.Shelters.AnyAsync(s => s.CrisisEventId == crisisEventId, ct) ||
               await _db.Campaigns.AnyAsync(c => c.CrisisEventId == crisisEventId, ct);
    }

    public async Task<Dictionary<Guid, (int Total, int Resolved)>> GetRequestTotalsByCrisisAsync(CancellationToken ct = default)
    {
        var grouped = await _db.AssistanceRequests
            .AsNoTracking()
            .GroupBy(r => r.CrisisEventId)
            .Select(g => new
            {
                CrisisId = g.Key,
                Total = g.Count(),
                Resolved = g.Count(r => r.Status == RequestStatus.Closed || r.Status == RequestStatus.Delivered)
            })
            .ToListAsync(ct);

        return grouped.ToDictionary(x => x.CrisisId, x => (x.Total, x.Resolved));
    }

    public async Task<IReadOnlyList<Organisation>> ListOrganisationsAsync(CancellationToken ct = default)
        => await _db.Organisations.AsNoTracking().OrderBy(o => o.Name).ToListAsync(ct);

    public Task<Organisation?> GetOrganisationByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Organisations.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task AddOrganisationAsync(Organisation organisation, CancellationToken ct = default)
        => await _db.Organisations.AddAsync(organisation, ct);

    public void RemoveOrganisation(Organisation organisation) => _db.Organisations.Remove(organisation);

    public async Task<bool> OrganisationHasDependenciesAsync(Guid organisationId, CancellationToken ct = default)
    {
        return await _db.Users.AnyAsync(u => u.OrganisationId == organisationId, ct) ||
               await _db.Shelters.AnyAsync(s => s.OrganisationId == organisationId, ct) ||
               await _db.Warehouses.AnyAsync(w => w.OrganisationId == organisationId, ct) ||
               await _db.PartnerRequests.AnyAsync(p => p.RequestingOrganisationId == organisationId || p.PartnerOrganisationId == organisationId, ct);
    }

    public async Task<(bool DbHealthy, int DbLatencyMs, int OutboxPendingCount, int OutboxFailedCount, IReadOnlyList<OutboxMessage> RecentOutboxFailures)> GetHealthSnapshotAsync(CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        bool dbHealthy;
        try
        {
            dbHealthy = await _db.Database.CanConnectAsync(ct);
        }
        catch
        {
            dbHealthy = false;
        }
        sw.Stop();

        if (!dbHealthy)
        {
            return (false, (int)sw.ElapsedMilliseconds, 0, 0, Array.Empty<OutboxMessage>());
        }

        var pending = await _db.OutboxMessages.CountAsync(m => m.ProcessedAtUtc == null, ct);
        var failedCount = await _db.OutboxMessages.CountAsync(m => m.ProcessedAtUtc == null && m.AttemptCount > 0, ct);
        var failures = await _db.OutboxMessages
            .AsNoTracking()
            .Where(m => m.LastError != null)
            .OrderByDescending(m => m.OccurredAtUtc)
            .Take(10)
            .ToListAsync(ct);

        return (true, (int)sw.ElapsedMilliseconds, pending, failedCount, failures);
    }
}
