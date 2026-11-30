using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.DTOs.Shelters;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

/// <summary>
/// Application service managing shelters, facilities, concurrency-safe allocations,
/// check-in/out occupancy tracking, strategy-driven shelter matching, and extra resource requests.
/// </summary>
public class ShelterService : IShelterService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IShelterRepository _shelters;
    private readonly IUserRepository _users;
    private readonly IModuleDContextRepository _contextRepo;
    private readonly IAiRecommendationRepository _recommendations;
    private readonly IShelterMatchingStrategy _matchingStrategy;
    private readonly IMapService _mapService;
    private readonly IAuditService _audit;
    private readonly IDomainEventPublisher _events;
    private readonly IUnitOfWork _uow;

    public ShelterService(
        IShelterRepository shelters,
        IUserRepository users,
        IModuleDContextRepository contextRepo,
        IAiRecommendationRepository recommendations,
        IShelterMatchingStrategy matchingStrategy,
        IMapService mapService,
        IAuditService audit,
        IDomainEventPublisher events,
        IUnitOfWork uow)
    {
        _shelters = shelters;
        _users = users;
        _contextRepo = contextRepo;
        _recommendations = recommendations;
        _matchingStrategy = matchingStrategy;
        _mapService = mapService;
        _audit = audit;
        _events = events;
        _uow = uow;
    }

    public async Task<PagedResult<ShelterDto>> ListAsync(
        ShelterFilterQuery query,
        bool isAuthenticated,
        CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var all = await _shelters.ListAsync(ct);

        IEnumerable<Shelter> filtered = all;

        if (!isAuthenticated)
        {
            filtered = filtered.Where(s => s.Status is ShelterStatus.Open or ShelterStatus.Full);
        }
        else if (!query.IncludeAllStatuses && !query.Status.HasValue)
        {
            filtered = filtered.Where(s => s.Status != ShelterStatus.Closed);
        }

        if (query.CrisisEventId.HasValue)
            filtered = filtered.Where(s => s.CrisisEventId == query.CrisisEventId.Value);

        if (!string.IsNullOrWhiteSpace(query.District))
            filtered = filtered.Where(s => string.Equals(s.District, query.District.Trim(), StringComparison.OrdinalIgnoreCase));

        if (query.Status.HasValue)
            filtered = filtered.Where(s => s.Status == query.Status.Value);

        if (query.IsAccessible.HasValue)
            filtered = filtered.Where(s => s.IsAccessible == query.IsAccessible.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(s =>
                s.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.AddressText.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (s.District?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var list = filtered.ToList();
        var facilities = await _shelters.GetFacilitiesForSheltersAsync(list.Select(s => s.Id), ct);
        var facilitiesMap = facilities
            .GroupBy(f => f.ShelterId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<ShelterFacility>)g.ToList());

        if (query.Facility.HasValue)
        {
            list = list.Where(s =>
                facilitiesMap.TryGetValue(s.Id, out var fs) &&
                fs.Any(f => f.IsAvailable && f.Type == query.Facility.Value)).ToList();
        }

        var desc = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<Shelter> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "capacity" => desc ? list.OrderByDescending(s => s.Capacity) : list.OrderBy(s => s.Capacity),
            "occupancy" => desc ? list.OrderByDescending(s => s.CurrentOccupancy) : list.OrderBy(s => s.CurrentOccupancy),
            "available" => desc
                ? list.OrderByDescending(s => s.Capacity - s.CurrentOccupancy)
                : list.OrderBy(s => s.Capacity - s.CurrentOccupancy),
            "createdat" => desc ? list.OrderByDescending(s => s.CreatedAtUtc) : list.OrderBy(s => s.CreatedAtUtc),
            _ => desc ? list.OrderByDescending(s => s.Name) : list.OrderBy(s => s.Name)
        };

        var totalCount = list.Count;
        var pageItems = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => MapToDto(
                s,
                facilitiesMap.TryGetValue(s.Id, out var fs) ? fs : Array.Empty<ShelterFacility>(),
                isAuthenticated))
            .ToList();

        return new PagedResult<ShelterDto>(pageItems, totalCount, page, pageSize);
    }

    public async Task<ShelterDto> GetByIdAsync(Guid id, bool isAuthenticated, CancellationToken ct = default)
    {
        var shelter = await _shelters.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Shelter not found.");

        if (!isAuthenticated && shelter.Status is not (ShelterStatus.Open or ShelterStatus.Full))
            throw new AppException(404, "Shelter not found.");

        var facilities = await _shelters.GetFacilitiesAsync(shelter.Id, ct);
        return MapToDto(shelter, facilities, isAuthenticated);
    }

    public async Task<ShelterDto> CreateAsync(
        Guid actorId,
        CreateShelterRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        var org = await _contextRepo.GetOrganisationByIdAsync(req.OrganisationId, ct)
            ?? throw new AppException(404, "Organisation not found.");

        if (req.CrisisEventId.HasValue && await _contextRepo.GetCrisisByIdAsync(req.CrisisEventId.Value, ct) is null)
            throw new AppException(404, "Crisis event not found.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var shelter = new Shelter
            {
                Name = req.Name.Trim(),
                OrganisationId = org.Id,
                CrisisEventId = req.CrisisEventId,
                OperationalAreaId = req.OperationalAreaId,
                AddressText = req.AddressText.Trim(),
                Latitude = req.Latitude,
                Longitude = req.Longitude,
                Capacity = req.Capacity,
                CurrentOccupancy = 0,
                IsAccessible = req.IsAccessible,
                Status = req.Capacity == 0 && req.Status == ShelterStatus.Open ? ShelterStatus.Full : req.Status,
                ContactPhone = req.ContactPhone?.Trim(),
                ContactPerson = req.ContactPerson?.Trim(),
                District = req.District?.Trim(),
                Province = req.Province?.Trim(),
                ManagerUserId = req.ManagerUserId ?? actor.Id
            };

            await _shelters.AddAsync(shelter, innerCt);

            var addedFacilities = new List<ShelterFacility>();
            if (req.Facilities is { Count: > 0 })
            {
                foreach (var f in req.Facilities.GroupBy(x => x.Type).Select(g => g.First()))
                {
                    var facility = new ShelterFacility
                    {
                        ShelterId = shelter.Id,
                        Type = f.Type,
                        IsAvailable = f.IsAvailable,
                        Notes = f.Notes?.Trim()
                    };
                    addedFacilities.Add(facility);
                    await _shelters.AddFacilityAsync(facility, innerCt);
                }
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_CREATED", "Shelter", shelter.Id.ToString(),
                $"Created shelter '{shelter.Name}' with capacity {shelter.Capacity}.",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, shelter.Status, DateTime.UtcNow),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return MapToDto(shelter, addedFacilities, isAuthenticated: true);
        }, ct);
    }

    public async Task<ShelterDto> UpdateAsync(
        Guid actorId,
        Guid id,
        UpdateShelterRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var shelter = await _shelters.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Shelter not found.");

            if (req.Capacity < shelter.CurrentOccupancy)
                throw new AppException(422, $"Capacity ({req.Capacity}) cannot be less than current occupancy ({shelter.CurrentOccupancy}).");

            var previousStatus = shelter.Status;
            shelter.Name = req.Name.Trim();
            shelter.CrisisEventId = req.CrisisEventId;
            shelter.OperationalAreaId = req.OperationalAreaId;
            shelter.AddressText = req.AddressText.Trim();
            shelter.Latitude = req.Latitude;
            shelter.Longitude = req.Longitude;
            shelter.Capacity = req.Capacity;
            shelter.IsAccessible = req.IsAccessible;
            shelter.ContactPhone = req.ContactPhone?.Trim();
            shelter.ContactPerson = req.ContactPerson?.Trim();
            shelter.District = req.District?.Trim();
            shelter.Province = req.Province?.Trim();
            shelter.ManagerUserId = req.ManagerUserId ?? shelter.ManagerUserId;

            if (req.Status is ShelterStatus.Closed or ShelterStatus.Planned)
            {
                shelter.Status = req.Status;
            }
            else
            {
                shelter.Status = shelter.CurrentOccupancy >= shelter.Capacity ? ShelterStatus.Full : ShelterStatus.Open;
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_UPDATED", "Shelter", shelter.Id.ToString(),
                $"Updated shelter '{shelter.Name}'.",
                originalValue: previousStatus.ToString(),
                newValue: shelter.Status.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, shelter.Status, DateTime.UtcNow),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            var facilities = await _shelters.GetFacilitiesAsync(shelter.Id, innerCt);
            return MapToDto(shelter, facilities, isAuthenticated: true);
        }, ct);
    }

    public async Task DeleteAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var shelter = await _shelters.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Shelter not found.");

            var allocations = await _shelters.GetAllocationsAsync(shelter.Id, innerCt);
            if (allocations.Any(a => a.Status is ShelterAllocationStatus.Reserved or ShelterAllocationStatus.CheckedIn))
                throw new AppException(409, "Cannot close or delete a shelter with active allocations.");

            if (allocations.Count > 0)
            {
                shelter.Status = ShelterStatus.Closed;
            }
            else
            {
                _shelters.Remove(shelter);
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_DELETED", "Shelter", shelter.Id.ToString(),
                $"Removed/closed shelter '{shelter.Name}'.",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, ShelterStatus.Closed, DateTime.UtcNow),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<IReadOnlyList<ShelterFacilityDto>> ListFacilitiesAsync(Guid shelterId, CancellationToken ct = default)
    {
        var shelter = await _shelters.GetByIdAsync(shelterId, ct)
            ?? throw new AppException(404, "Shelter not found.");

        var facilities = await _shelters.GetFacilitiesAsync(shelter.Id, ct);
        return facilities
            .Select(f => new ShelterFacilityDto(f.Id, f.ShelterId, f.Type, f.IsAvailable, f.Notes))
            .ToList();
    }

    public async Task<ShelterFacilityDto> UpsertFacilityAsync(
        Guid actorId,
        Guid shelterId,
        UpsertShelterFacilityRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var shelter = await _shelters.GetByIdAsync(shelterId, innerCt)
                ?? throw new AppException(404, "Shelter not found.");

            var existing = await _shelters.GetFacilityByTypeAsync(shelter.Id, req.Type, innerCt);
            if (existing is null)
            {
                existing = new ShelterFacility
                {
                    ShelterId = shelter.Id,
                    Type = req.Type,
                    IsAvailable = req.IsAvailable,
                    Notes = req.Notes?.Trim()
                };
                await _shelters.AddFacilityAsync(existing, innerCt);
            }
            else
            {
                existing.IsAvailable = req.IsAvailable;
                existing.Notes = req.Notes?.Trim();
            }

            if (req.Type == FacilityType.Wheelchair && req.IsAvailable)
                shelter.IsAccessible = true;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_FACILITY_UPDATED", "ShelterFacility", existing.Id.ToString(),
                $"Facility {req.Type} available={req.IsAvailable} on shelter {shelter.Id}.",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, shelter.Status, DateTime.UtcNow),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return new ShelterFacilityDto(existing.Id, existing.ShelterId, existing.Type, existing.IsAvailable, existing.Notes);
        }, ct);
    }

    public async Task DeleteFacilityAsync(Guid actorId, Guid shelterId, Guid facilityId, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var facility = await _shelters.GetFacilityByIdAsync(facilityId, innerCt);
            if (facility is null || facility.ShelterId != shelterId)
                throw new AppException(404, "Shelter facility not found.");

            _shelters.RemoveFacility(facility);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_FACILITY_REMOVED", "ShelterFacility", facilityId.ToString(),
                $"Removed facility {facility.Type} from shelter {shelterId}.",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ShelterOccupancyChangedEvent(shelterId, 0, 0, ShelterStatus.Open, DateTime.UtcNow),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<IReadOnlyList<ShelterAllocationDto>> ListAllocationsAsync(
        Guid actorId,
        Guid shelterId,
        CancellationToken ct = default)
    {
        await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        var shelter = await _shelters.GetByIdAsync(shelterId, ct)
            ?? throw new AppException(404, "Shelter not found.");

        var allocations = await _shelters.GetAllocationsAsync(shelterId, ct);
        var result = new List<ShelterAllocationDto>(allocations.Count);
        foreach (var a in allocations)
        {
            var household = await _shelters.GetHouseholdProfileAsync(a.HouseholdProfileId, ct);
            result.Add(new ShelterAllocationDto(
                a.Id, a.ShelterId, shelter.Name, a.HouseholdProfileId,
                household?.HouseholdName ?? "Household",
                a.RequestId, a.PeopleCount, a.Status, a.AiRecommendationId,
                a.AllocatedByUserId, a.AllocatedAtUtc, a.CheckedInAtUtc, a.CheckedOutAtUtc));
        }
        return result;
    }

    public async Task<ShelterAllocationDto> AllocateAsync(
        Guid actorId,
        Guid shelterId,
        AllocateShelterRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        if (req.PeopleCount <= 0)
            throw new AppException(422, "PeopleCount must be greater than zero.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var shelter = await _shelters.GetByIdAsync(shelterId, innerCt)
                ?? throw new AppException(404, "Shelter not found.");

            if (shelter.Status is ShelterStatus.Closed or ShelterStatus.Planned)
                throw new AppException(409, "Shelter is not open for allocations.");

            if (shelter.CurrentOccupancy + req.PeopleCount > shelter.Capacity)
                throw new AppException(409, $"Insufficient shelter capacity ({shelter.Capacity - shelter.CurrentOccupancy} beds available, {req.PeopleCount} requested).");

            var household = await ResolveOrCreateHouseholdAsync(
                actor.Id, req.HouseholdProfileId, req.HeadOfHousehold, req.PeopleCount, req.SpecialNeeds, req.RequestId, innerCt);

            var now = DateTime.UtcNow;
            var prevOccupancy = shelter.CurrentOccupancy;
            shelter.CurrentOccupancy += req.PeopleCount;
            shelter.Status = shelter.CurrentOccupancy >= shelter.Capacity ? ShelterStatus.Full : ShelterStatus.Open;

            var allocation = new ShelterAllocation
            {
                ShelterId = shelter.Id,
                HouseholdProfileId = household.Id,
                RequestId = req.RequestId,
                PeopleCount = req.PeopleCount,
                Status = req.CheckInImmediately ? ShelterAllocationStatus.CheckedIn : ShelterAllocationStatus.Reserved,
                AiRecommendationId = req.AiRecommendationId,
                AllocatedByUserId = actor.Id,
                AllocatedAtUtc = now,
                CheckedInAtUtc = req.CheckInImmediately ? now : null
            };
            await _shelters.AddAllocationAsync(allocation, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                req.CheckInImmediately ? "SHELTER_CHECKED_IN" : "SHELTER_ALLOCATED",
                "ShelterAllocation", allocation.Id.ToString(),
                $"Allocated {req.PeopleCount} beds for {household.HouseholdName} at {shelter.Name}.",
                originalValue: prevOccupancy.ToString(),
                newValue: shelter.CurrentOccupancy.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, shelter.Status, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new ShelterAllocationDto(
                allocation.Id, shelter.Id, shelter.Name, household.Id, household.HouseholdName,
                allocation.RequestId, allocation.PeopleCount, allocation.Status, allocation.AiRecommendationId,
                allocation.AllocatedByUserId, allocation.AllocatedAtUtc, allocation.CheckedInAtUtc, allocation.CheckedOutAtUtc);
        }, ct);
    }

    public async Task<ShelterDto> CheckInAsync(
        Guid actorId,
        Guid shelterId,
        CheckInShelterRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var shelter = await _shelters.GetByIdAsync(shelterId, innerCt)
                ?? throw new AppException(404, "Shelter not found.");

            var now = DateTime.UtcNow;

            if (req.AllocationId.HasValue)
            {
                var allocation = await _shelters.GetAllocationByIdAsync(req.AllocationId.Value, innerCt);
                if (allocation is null || allocation.ShelterId != shelterId)
                    throw new AppException(404, "Shelter allocation not found.");

                if (allocation.Status != ShelterAllocationStatus.Reserved)
                    throw new AppException(409, $"Allocation in status '{allocation.Status}' cannot be checked in.");

                allocation.Status = ShelterAllocationStatus.CheckedIn;
                allocation.CheckedInAtUtc = now;

                await _audit.RecordAsync(
                    actor.Id, actor.FullName, actor.Role.ToString(),
                    "SHELTER_CHECKED_IN", "ShelterAllocation", allocation.Id.ToString(),
                    $"Checked in reserved allocation {allocation.Id} ({allocation.PeopleCount} people).",
                    originalValue: ShelterAllocationStatus.Reserved.ToString(),
                    newValue: ShelterAllocationStatus.CheckedIn.ToString(),
                    ip: ip, ct: innerCt);

                await _events.PublishAsync(
                    new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, shelter.Status, now),
                    innerCt);

                await _uow.SaveChangesAsync(innerCt);
            }
            else
            {
                if (req.PeopleCount <= 0)
                    throw new AppException(422, "PeopleCount must be greater than zero.");

                if (shelter.Status is ShelterStatus.Closed or ShelterStatus.Planned)
                    throw new AppException(409, "Shelter is not open for check-in.");

                if (shelter.CurrentOccupancy + req.PeopleCount > shelter.Capacity)
                    throw new AppException(409, $"Shelter does not have enough remaining capacity ({shelter.Capacity - shelter.CurrentOccupancy} beds left).");

                var household = await ResolveOrCreateHouseholdAsync(
                    actor.Id, req.HouseholdProfileId, req.HeadOfHousehold, req.PeopleCount, req.SpecialNeeds, req.RequestId, innerCt);

                var prevOccupancy = shelter.CurrentOccupancy;
                shelter.CurrentOccupancy += req.PeopleCount;
                shelter.Status = shelter.CurrentOccupancy >= shelter.Capacity ? ShelterStatus.Full : ShelterStatus.Open;

                var allocation = new ShelterAllocation
                {
                    ShelterId = shelter.Id,
                    HouseholdProfileId = household.Id,
                    RequestId = req.RequestId,
                    PeopleCount = req.PeopleCount,
                    Status = ShelterAllocationStatus.CheckedIn,
                    AllocatedByUserId = actor.Id,
                    AllocatedAtUtc = now,
                    CheckedInAtUtc = now
                };
                await _shelters.AddAllocationAsync(allocation, innerCt);

                await _audit.RecordAsync(
                    actor.Id, actor.FullName, actor.Role.ToString(),
                    "SHELTER_CHECKED_IN", "Shelter", shelter.Id.ToString(),
                    $"Walk-in check-in of {req.PeopleCount} people ({household.HouseholdName}).",
                    originalValue: prevOccupancy.ToString(),
                    newValue: shelter.CurrentOccupancy.ToString(),
                    ip: ip, ct: innerCt);

                await _events.PublishAsync(
                    new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, shelter.Status, now),
                    innerCt);

                await _uow.SaveChangesAsync(innerCt);
            }

            var facilities = await _shelters.GetFacilitiesAsync(shelter.Id, innerCt);
            return MapToDto(shelter, facilities, isAuthenticated: true);
        }, ct);
    }

    public async Task<ShelterDto> CheckOutAsync(
        Guid actorId,
        Guid shelterId,
        CheckOutShelterRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var shelter = await _shelters.GetByIdAsync(shelterId, innerCt)
                ?? throw new AppException(404, "Shelter not found.");

            var allocation = await _shelters.GetAllocationByIdAsync(req.AllocationId, innerCt);
            if (allocation is null || allocation.ShelterId != shelterId)
                throw new AppException(404, "Shelter allocation not found.");

            if (allocation.Status is not (ShelterAllocationStatus.CheckedIn or ShelterAllocationStatus.Reserved))
                throw new AppException(409, $"Allocation in status '{allocation.Status}' cannot be checked out.");

            var now = DateTime.UtcNow;
            var prevOccupancy = shelter.CurrentOccupancy;

            allocation.Status = ShelterAllocationStatus.CheckedOut;
            allocation.CheckedOutAtUtc = now;

            shelter.CurrentOccupancy = Math.Max(0, shelter.CurrentOccupancy - allocation.PeopleCount);
            if (shelter.Status == ShelterStatus.Full && shelter.CurrentOccupancy < shelter.Capacity)
                shelter.Status = ShelterStatus.Open;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_CHECKED_OUT", "Shelter", shelter.Id.ToString(),
                $"Checked out allocation {allocation.Id} ({allocation.PeopleCount} people).",
                originalValue: prevOccupancy.ToString(),
                newValue: shelter.CurrentOccupancy.ToString(),
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ShelterOccupancyChangedEvent(shelter.Id, shelter.CurrentOccupancy, shelter.Capacity, shelter.Status, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            var facilities = await _shelters.GetFacilitiesAsync(shelter.Id, innerCt);
            return MapToDto(shelter, facilities, isAuthenticated: true);
        }, ct);
    }

    public async Task<ShelterRecommendationResponseDto> RecommendAsync(
        Guid actorId,
        Guid requestId,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator, UserRole.CaseManager);

        var request = await _contextRepo.GetRequestByIdAsync(requestId, ct)
            ?? throw new AppException(404, "Assistance request not found.");

        HouseholdProfile? household = null;
        if (request.HouseholdProfileId.HasValue)
            household = await _shelters.GetHouseholdProfileAsync(request.HouseholdProfileId.Value, ct);

        var shelters = await _shelters.ListAsync(ct);
        var facilities = await _shelters.GetFacilitiesForSheltersAsync(shelters.Select(s => s.Id), ct);
        var facilitiesMap = facilities
            .GroupBy(f => f.ShelterId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<ShelterFacility>)g.ToList());

        var distances = new Dictionary<Guid, decimal>();
        if (request.Latitude.HasValue && request.Longitude.HasValue)
        {
            foreach (var s in shelters)
            {
                decimal km;
                try
                {
                    var route = await _mapService.GetRouteAsync(
                        request.Latitude.Value, request.Longitude.Value, s.Latitude, s.Longitude, ct);
                    km = route.DistanceKm;
                }
                catch
                {
                    km = GeoDistance.CalculateKm(request.Latitude.Value, request.Longitude.Value, s.Latitude, s.Longitude);
                }
                distances[s.Id] = km;
            }
        }

        var ranked = _matchingStrategy.RankShelters(new ShelterMatchingContext(
            request, household, shelters, facilitiesMap, distances));

        var top = ranked.FirstOrDefault();
        var now = DateTime.UtcNow;

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var recommendation = new AiRecommendation
            {
                Type = AiRecommendationType.ShelterMatch,
                TargetEntityType = "AssistanceRequest",
                TargetEntityId = top?.ShelterId ?? request.Id,
                RequestId = request.Id,
                ModelName = "ReliefHub-ShelterMatchingStrategy",
                ModelVersion = "v1.0",
                InputSummary = $"Request {request.ReferenceNumber}, householdSize={request.HouseholdSize ?? request.PeopleAffected}, category={request.Category}",
                OutputJson = JsonSerializer.Serialize(ranked, JsonOptions),
                SuggestedValue = top?.ShelterId.ToString() ?? string.Empty,
                ConfidenceScore = top is null ? 0m : Math.Round(Math.Min(1m, top.SuitabilityScore / 100m), 4),
                Rationale = top is null
                    ? "No eligible open shelters matched."
                    : $"Top match: {top.ShelterName} (score {top.SuitabilityScore}, distance {top.Distance}km, available {top.AvailableCapacity}).",
                IsFallbackRule = true,
                Status = RecommendationStatus.Pending,
                CreatedAtUtc = now
            };

            await _recommendations.AddAsync(recommendation, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_RECOMMENDATION_CREATED", "AiRecommendation", recommendation.Id.ToString(),
                $"Generated shelter match recommendation for request {request.ReferenceNumber} ({ranked.Count} candidates).",
                newValue: recommendation.SuggestedValue,
                isAiRelated: true,
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new Events.AiRecommendationCreatedEvent(
                    recommendation.Id,
                    recommendation.Type,
                    recommendation.RequestId,
                    recommendation.TargetEntityId,
                    recommendation.ConfidenceScore,
                    now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new ShelterRecommendationResponseDto(recommendation.Id, recommendation.Status, request.Id, ranked);
        }, ct);
    }

    public async Task<ShelterResourceRequestDto> RequestExtraResourcesAsync(
        Guid actorId,
        Guid shelterId,
        RequestExtraShelterResourcesRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.ShelterAdmin, UserRole.EmergencyCoordinator);

        var shelter = await _shelters.GetByIdAsync(shelterId, ct)
            ?? throw new AppException(404, "Shelter not found.");

        Guid partnerOrgId;
        if (req.PartnerOrganisationId.HasValue)
        {
            var partner = await _contextRepo.GetOrganisationByIdAsync(req.PartnerOrganisationId.Value, ct)
                ?? throw new AppException(404, "Partner organisation not found.");
            partnerOrgId = partner.Id;
        }
        else
        {
            var orgs = await _contextRepo.ListOrganisationsAsync(ct);
            var partner = orgs.FirstOrDefault(o => o.IsActive && o.Id != shelter.OrganisationId)
                ?? orgs.FirstOrDefault()
                ?? throw new AppException(422, "No partner organisation available to receive the request.");
            partnerOrgId = partner.Id;
        }

        var crisisId = req.CrisisEventId ?? shelter.CrisisEventId;
        if (!crisisId.HasValue)
        {
            var activeCrisis = await _contextRepo.GetFirstActiveCrisisAsync(ct)
                ?? throw new AppException(422, "CrisisEventId is required when shelter is not linked to a crisis event.");
            crisisId = activeCrisis.Id;
        }

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var now = DateTime.UtcNow;
            var partnerRequest = new PartnerRequest
            {
                RequestingOrganisationId = shelter.OrganisationId,
                PartnerOrganisationId = partnerOrgId,
                Type = req.Type,
                Description = $"[Shelter: {shelter.Name}] {req.Description.Trim()}",
                ResourceTypeId = req.ResourceTypeId,
                Quantity = req.Quantity,
                Status = PartnerRequestStatus.Pending,
                CrisisEventId = crisisId.Value,
                CreatedByUserId = actor.Id,
                CreatedAtUtc = now
            };

            await _contextRepo.AddPartnerRequestAsync(partnerRequest, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SHELTER_EXTRA_RESOURCES_REQUESTED", "PartnerRequest", partnerRequest.Id.ToString(),
                $"Shelter '{shelter.Name}' requested extra resources from partner {partnerOrgId}.",
                newValue: partnerRequest.Description,
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new PartnerResourceRequestedEvent(partnerRequest.Id, shelter.Id, partnerOrgId, crisisId.Value, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new ShelterResourceRequestDto(
                partnerRequest.Id, shelter.Id, partnerRequest.RequestingOrganisationId,
                partnerRequest.PartnerOrganisationId, partnerRequest.Type, partnerRequest.Description,
                partnerRequest.ResourceTypeId, partnerRequest.Quantity, partnerRequest.Status,
                partnerRequest.CrisisEventId, partnerRequest.CreatedAtUtc);
        }, ct);
    }

    private async Task<HouseholdProfile> ResolveOrCreateHouseholdAsync(
        Guid actorId,
        Guid? householdProfileId,
        string? headOfHousehold,
        int peopleCount,
        List<string>? specialNeeds,
        Guid? requestId,
        CancellationToken ct)
    {
        if (householdProfileId.HasValue)
        {
            return await _shelters.GetHouseholdProfileAsync(householdProfileId.Value, ct)
                ?? throw new AppException(404, "Household profile not found.");
        }

        if (requestId.HasValue)
        {
            var request = await _contextRepo.GetRequestByIdAsync(requestId.Value, ct)
                ?? throw new AppException(404, "Assistance request not found.");
            if (request.HouseholdProfileId.HasValue)
            {
                var linked = await _shelters.GetHouseholdProfileAsync(request.HouseholdProfileId.Value, ct);
                if (linked is not null) return linked;
            }
        }

        var name = string.IsNullOrWhiteSpace(headOfHousehold)
            ? throw new AppException(400, "HeadOfHousehold or HouseholdProfileId is required.")
            : headOfHousehold.Trim();

        var created = new HouseholdProfile
        {
            UserId = actorId,
            HouseholdName = name,
            MemberCount = peopleCount,
            SpecialNeedsJson = specialNeeds is { Count: > 0 } ? JsonSerializer.Serialize(specialNeeds, JsonOptions) : "[]"
        };
        await _shelters.AddHouseholdProfileAsync(created, ct);
        return created;
    }

    private static ShelterDto MapToDto(
        Shelter s,
        IReadOnlyList<ShelterFacility> facilities,
        bool isAuthenticated)
    {
        var available = facilities.Where(f => f.IsAvailable).ToList();

        var facilityNames = available
            .Select(f => string.IsNullOrWhiteSpace(f.Notes) ? f.Type.ToString() : $"{f.Type}: {f.Notes}")
            .ToList();

        var accessibility = new List<string>();
        if (s.IsAccessible)
            accessibility.Add("Wheelchair accessible");
        foreach (var wf in available.Where(f => f.Type == FacilityType.Wheelchair))
        {
            var label = string.IsNullOrWhiteSpace(wf.Notes) ? "Wheelchair access" : wf.Notes;
            if (!accessibility.Contains(label, StringComparer.OrdinalIgnoreCase))
                accessibility.Add(label);
        }

        var services = available.Select(f => f.Type switch
        {
            FacilityType.Medical => "Medical checkups",
            FacilityType.Food => "Daily meals",
            FacilityType.Water => "Clean drinking water",
            FacilityType.Sanitation => "Sanitation & hygiene",
            FacilityType.Childcare => "Child care",
            FacilityType.Power => "Backup power",
            FacilityType.Isolation => "Isolation ward",
            _ => f.Type.ToString()
        }).Distinct().ToList();

        return new ShelterDto(
            Id: s.Id,
            Name: s.Name,
            Location: new GeoLocationDto(s.Latitude, s.Longitude, s.AddressText, s.District, s.Province),
            TotalCapacity: s.Capacity,
            CurrentOccupancy: s.CurrentOccupancy,
            AvailableCapacity: Math.Max(0, s.Capacity - s.CurrentOccupancy),
            Status: s.Status,
            Facilities: facilityNames,
            AccessibilityFeatures: accessibility,
            Services: services,
            ContactPerson: isAuthenticated ? (s.ContactPerson ?? "Shelter Coordinator") : "Relief Operations Desk",
            ContactPhone: isAuthenticated ? (s.ContactPhone ?? string.Empty) : string.Empty,
            IsActive: s.Status is ShelterStatus.Open or ShelterStatus.Full,
            CrisisEventId: s.CrisisEventId,
            OrganisationId: s.OrganisationId,
            OperationalAreaId: s.OperationalAreaId,
            IsAccessible: s.IsAccessible);
    }
}
