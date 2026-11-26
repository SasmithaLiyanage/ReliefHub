using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Repositories;

/// <summary>Repository pattern: EF Core implementation of <see cref="IAiRecommendationRepository"/>.</summary>
public class AiRecommendationRepository : IAiRecommendationRepository
{
    private readonly AppDbContext _db;
    public AiRecommendationRepository(AppDbContext db) => _db = db;

    public Task<AiRecommendation?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.AiRecommendations.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddAsync(AiRecommendation recommendation, CancellationToken ct = default)
        => await _db.AiRecommendations.AddAsync(recommendation, ct);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="IModuleDContextRepository"/>.</summary>
public class ModuleDContextRepository : IModuleDContextRepository
{
    private readonly AppDbContext _db;
    public ModuleDContextRepository(AppDbContext db) => _db = db;

    public Task<AssistanceRequest?> GetRequestByIdAsync(Guid requestId, CancellationToken ct = default)
        => _db.AssistanceRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);

    public async Task<IReadOnlyList<AssistanceRequest>> ListRequestsAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.AssistanceRequests.AsNoTracking();
        if (crisisEventId.HasValue)
            q = q.Where(r => r.CrisisEventId == crisisEventId.Value);
        return await q.ToListAsync(ct);
    }

    public Task<CrisisEvent?> GetCrisisByIdAsync(Guid crisisEventId, CancellationToken ct = default)
        => _db.CrisisEvents.AsNoTracking().FirstOrDefaultAsync(c => c.Id == crisisEventId, ct);

    public Task<CrisisEvent?> GetFirstActiveCrisisAsync(CancellationToken ct = default)
        => _db.CrisisEvents.AsNoTracking()
            .Where(c => c.Status == CrisisStatus.Active)
            .OrderByDescending(c => c.StartedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task<Organisation?> GetOrganisationByIdAsync(Guid organisationId, CancellationToken ct = default)
        => _db.Organisations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == organisationId, ct);

    public async Task<IReadOnlyList<Organisation>> ListOrganisationsAsync(CancellationToken ct = default)
        => await _db.Organisations.AsNoTracking().OrderBy(o => o.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<OperationalArea>> ListOperationalAreasAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.OperationalAreas.AsNoTracking();
        if (crisisEventId.HasValue)
            q = q.Where(a => a.CrisisEventId == crisisEventId.Value);
        return await q.OrderBy(a => a.Name).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceArea>> ListServiceAreasAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.ServiceAreas.AsNoTracking();
        if (crisisEventId.HasValue)
            q = q.Where(a => a.CrisisEventId == crisisEventId.Value);
        return await q.OrderBy(a => a.Name).ToListAsync(ct);
    }

    public async Task AddPartnerRequestAsync(PartnerRequest request, CancellationToken ct = default)
        => await _db.PartnerRequests.AddAsync(request, ct);

    public async Task AddCommunicationBatchAsync(CommunicationBatch batch, CancellationToken ct = default)
        => await _db.CommunicationBatches.AddAsync(batch, ct);
}

/// <summary>Repository pattern: EF Core implementation of <see cref="IRouteCacheRepository"/>.</summary>
public class RouteCacheRepository : IRouteCacheRepository
{
    private readonly AppDbContext _db;
    public RouteCacheRepository(AppDbContext db) => _db = db;

    public Task<RouteCache?> GetValidAsync(
        decimal originLat,
        decimal originLng,
        decimal destLat,
        decimal destLng,
        DateTime nowUtc,
        CancellationToken ct = default)
    {
        var oLat = Math.Round(originLat, 4);
        var oLng = Math.Round(originLng, 4);
        var dLat = Math.Round(destLat, 4);
        var dLng = Math.Round(destLng, 4);

        return _db.RouteCaches
            .AsNoTracking()
            .Where(r =>
                r.OriginLatitude == oLat &&
                r.OriginLongitude == oLng &&
                r.DestinationLatitude == dLat &&
                r.DestinationLongitude == dLng &&
                r.ExpiresAtUtc > nowUtc)
            .OrderByDescending(r => r.CachedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task AddAsync(RouteCache entry, CancellationToken ct = default)
    {
        entry.OriginLatitude = Math.Round(entry.OriginLatitude, 4);
        entry.OriginLongitude = Math.Round(entry.OriginLongitude, 4);
        entry.DestinationLatitude = Math.Round(entry.DestinationLatitude, 4);
        entry.DestinationLongitude = Math.Round(entry.DestinationLongitude, 4);
        await _db.RouteCaches.AddAsync(entry, ct);
    }
}
