using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Repositories;

/// <summary>Repository pattern: EF Core implementation of <see cref="IShelterRepository"/>.</summary>
public class ShelterRepository : IShelterRepository
{
    private readonly AppDbContext _db;

    public ShelterRepository(AppDbContext db) => _db = db;

    public Task<Shelter?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Shelters.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<Shelter>> ListAsync(CancellationToken ct = default)
        => await _db.Shelters.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);

    public async Task AddAsync(Shelter shelter, CancellationToken ct = default)
        => await _db.Shelters.AddAsync(shelter, ct);

    public void Remove(Shelter shelter) => _db.Shelters.Remove(shelter);

    public async Task<IReadOnlyList<ShelterFacility>> GetFacilitiesAsync(Guid shelterId, CancellationToken ct = default)
        => await _db.ShelterFacilities.AsNoTracking().Where(f => f.ShelterId == shelterId).ToListAsync(ct);

    public async Task<IReadOnlyList<ShelterFacility>> GetFacilitiesForSheltersAsync(IEnumerable<Guid> shelterIds, CancellationToken ct = default)
    {
        var ids = shelterIds.Distinct().ToList();
        if (ids.Count == 0) return Array.Empty<ShelterFacility>();
        return await _db.ShelterFacilities.AsNoTracking().Where(f => ids.Contains(f.ShelterId)).ToListAsync(ct);
    }

    public Task<ShelterFacility?> GetFacilityByIdAsync(Guid facilityId, CancellationToken ct = default)
        => _db.ShelterFacilities.FirstOrDefaultAsync(f => f.Id == facilityId, ct);

    public Task<ShelterFacility?> GetFacilityByTypeAsync(Guid shelterId, FacilityType type, CancellationToken ct = default)
        => _db.ShelterFacilities.FirstOrDefaultAsync(f => f.ShelterId == shelterId && f.Type == type, ct);

    public async Task AddFacilityAsync(ShelterFacility facility, CancellationToken ct = default)
        => await _db.ShelterFacilities.AddAsync(facility, ct);

    public void RemoveFacility(ShelterFacility facility) => _db.ShelterFacilities.Remove(facility);

    public async Task<IReadOnlyList<ShelterAllocation>> GetAllocationsAsync(Guid shelterId, CancellationToken ct = default)
        => await _db.ShelterAllocations.AsNoTracking()
            .Where(a => a.ShelterId == shelterId)
            .OrderByDescending(a => a.AllocatedAtUtc)
            .ToListAsync(ct);

    public Task<ShelterAllocation?> GetAllocationByIdAsync(Guid allocationId, CancellationToken ct = default)
        => _db.ShelterAllocations.FirstOrDefaultAsync(a => a.Id == allocationId, ct);

    public async Task AddAllocationAsync(ShelterAllocation allocation, CancellationToken ct = default)
        => await _db.ShelterAllocations.AddAsync(allocation, ct);

    public async Task AddHouseholdProfileAsync(HouseholdProfile profile, CancellationToken ct = default)
        => await _db.HouseholdProfiles.AddAsync(profile, ct);

    public Task<HouseholdProfile?> GetHouseholdProfileAsync(Guid id, CancellationToken ct = default)
        => _db.HouseholdProfiles.FirstOrDefaultAsync(h => h.Id == id, ct);
}
