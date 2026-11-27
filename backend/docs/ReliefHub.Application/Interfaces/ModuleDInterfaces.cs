using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.DTOs.Shelters;
using ReliefHub.Application.DTOs.Volunteers;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

// ─── Domain Events, Observer & Factory Patterns ────────────────────────────

/// <summary>Marker contract for domain events emitted by Module D workflows (Observer pattern).</summary>
public interface IDomainEvent
{
    string EventType { get; }
    string IdempotencyKey { get; }
    DateTime OccurredAtUtc { get; }
}

/// <summary>Observer notified when a domain event is published (Observer pattern).</summary>
public interface IDomainEventObserver
{
    Task HandleAsync(IDomainEvent domainEvent, CancellationToken ct = default);
}

/// <summary>Subject/Dispatcher that broadcasts domain events to registered observers and outbox (Observer pattern).</summary>
public interface IDomainEventPublisher
{
    Task PublishAsync(IDomainEvent domainEvent, CancellationToken ct = default);
}

/// <summary>Factory for constructing standardized OutboxMessage records from domain events (Factory pattern).</summary>
public interface IOutboxEventFactory
{
    OutboxMessage CreateOutboxMessage(IDomainEvent domainEvent);
}

// ─── Repository Contracts (Repository Pattern) ───────────────────────────────

/// <summary>Repository abstraction for Shelter and ShelterFacility entities (Repository pattern).</summary>
public interface IShelterRepository
{
    Task<Shelter?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Shelter>> ListAsync(CancellationToken ct = default);
    Task AddAsync(Shelter shelter, CancellationToken ct = default);
    void Remove(Shelter shelter);

    Task<IReadOnlyList<ShelterFacility>> GetFacilitiesAsync(Guid shelterId, CancellationToken ct = default);
    Task<IReadOnlyList<ShelterFacility>> GetFacilitiesForSheltersAsync(IEnumerable<Guid> shelterIds, CancellationToken ct = default);
    Task<ShelterFacility?> GetFacilityByIdAsync(Guid facilityId, CancellationToken ct = default);
    Task<ShelterFacility?> GetFacilityByTypeAsync(Guid shelterId, FacilityType type, CancellationToken ct = default);
    Task AddFacilityAsync(ShelterFacility facility, CancellationToken ct = default);
    void RemoveFacility(ShelterFacility facility);

    Task<IReadOnlyList<ShelterAllocation>> GetAllocationsAsync(Guid shelterId, CancellationToken ct = default);
    Task<ShelterAllocation?> GetAllocationByIdAsync(Guid allocationId, CancellationToken ct = default);
    Task AddAllocationAsync(ShelterAllocation allocation, CancellationToken ct = default);
    Task AddHouseholdProfileAsync(HouseholdProfile profile, CancellationToken ct = default);
    Task<HouseholdProfile?> GetHouseholdProfileAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Repository abstraction for Volunteer, Skill, Availability, Task, and Assignment entities (Repository pattern).</summary>
public interface IVolunteerRepository
{
    Task<Volunteer?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Volunteer?> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Volunteer>> ListAsync(CancellationToken ct = default);
    Task AddAsync(Volunteer volunteer, CancellationToken ct = default);

    Task<IReadOnlyList<Skill>> ListSkillsAsync(CancellationToken ct = default);
    Task<Skill?> GetSkillByIdAsync(Guid skillId, CancellationToken ct = default);
    Task<Skill?> GetSkillByNameAsync(string name, CancellationToken ct = default);
    Task AddSkillAsync(Skill skill, CancellationToken ct = default);

    Task<IReadOnlyList<VolunteerSkill>> GetVolunteerSkillsAsync(Guid volunteerId, CancellationToken ct = default);
    Task<IReadOnlyList<VolunteerSkill>> GetAllVolunteerSkillsAsync(CancellationToken ct = default);
    Task ReplaceVolunteerSkillsAsync(Guid volunteerId, IEnumerable<VolunteerSkill> skills, CancellationToken ct = default);

    Task<IReadOnlyList<VolunteerAvailability>> GetAvailabilitiesAsync(Guid volunteerId, CancellationToken ct = default);
    Task<IReadOnlyList<VolunteerAvailability>> GetAllAvailabilitiesAsync(CancellationToken ct = default);
    Task ReplaceAvailabilitiesAsync(Guid volunteerId, IEnumerable<VolunteerAvailability> slots, CancellationToken ct = default);

    Task<VolunteerTask?> GetTaskByIdAsync(Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<VolunteerTask>> ListTasksAsync(CancellationToken ct = default);
    Task AddTaskAsync(VolunteerTask task, CancellationToken ct = default);
    void RemoveTask(VolunteerTask task);

    Task<TaskAssignment?> GetAssignmentByIdAsync(Guid assignmentId, CancellationToken ct = default);
    Task<TaskAssignment?> GetAssignmentAsync(Guid taskId, Guid volunteerId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskAssignment>> GetAssignmentsForTaskAsync(Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskAssignment>> GetAllAssignmentsAsync(CancellationToken ct = default);
    Task AddAssignmentAsync(TaskAssignment assignment, CancellationToken ct = default);
}

/// <summary>Repository abstraction for AI recommendations generated by matching strategies (Repository pattern).</summary>
public interface IAiRecommendationRepository
{
    Task<AiRecommendation?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(AiRecommendation recommendation, CancellationToken ct = default);
}

/// <summary>Read/write repository for partner resource requests, organisations, and crises needed by Module D (Repository pattern).</summary>
public interface IModuleDContextRepository
{
    Task<AssistanceRequest?> GetRequestByIdAsync(Guid requestId, CancellationToken ct = default);
    Task<IReadOnlyList<AssistanceRequest>> ListRequestsAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task<CrisisEvent?> GetCrisisByIdAsync(Guid crisisEventId, CancellationToken ct = default);
    Task<CrisisEvent?> GetFirstActiveCrisisAsync(CancellationToken ct = default);
    Task<Organisation?> GetOrganisationByIdAsync(Guid organisationId, CancellationToken ct = default);
    Task<IReadOnlyList<Organisation>> ListOrganisationsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OperationalArea>> ListOperationalAreasAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceArea>> ListServiceAreasAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task AddPartnerRequestAsync(PartnerRequest request, CancellationToken ct = default);
    Task AddCommunicationBatchAsync(CommunicationBatch batch, CancellationToken ct = default);
}

/// <summary>Repository abstraction for RouteCache persistence (Repository pattern).</summary>
public interface IRouteCacheRepository
{
    Task<RouteCache?> GetValidAsync(decimal originLat, decimal originLng, decimal destLat, decimal destLng, DateTime nowUtc, CancellationToken ct = default);
    Task AddAsync(RouteCache entry, CancellationToken ct = default);
}

// ─── Strategy Contracts (Strategy Pattern) ──────────────────────────────────

/// <summary>Input context for IShelterMatchingStrategy evaluation.</summary>
public record ShelterMatchingContext(
    AssistanceRequest Request,
    HouseholdProfile? Household,
    IReadOnlyList<Shelter> Shelters,
    IReadOnlyDictionary<Guid, IReadOnlyList<ShelterFacility>> FacilitiesByShelter,
    IReadOnlyDictionary<Guid, decimal> DistancesKmByShelter);

/// <summary>Strategy contract for scoring and ranking shelters against a household's needs (Strategy pattern).</summary>
public interface IShelterMatchingStrategy
{
    IReadOnlyList<ShelterMatchDto> RankShelters(ShelterMatchingContext context);
}

/// <summary>Input context for IVolunteerMatchingStrategy evaluation.</summary>
public record VolunteerMatchingContext(
    VolunteerTask Task,
    string TargetLanguage,
    IReadOnlyList<Volunteer> Volunteers,
    IReadOnlyDictionary<Guid, string> UserNamesByUserId,
    IReadOnlyDictionary<Guid, IReadOnlyList<VolunteerSkill>> SkillsByVolunteer,
    IReadOnlyDictionary<Guid, IReadOnlyList<VolunteerAvailability>> AvailabilityByVolunteer,
    IReadOnlyDictionary<Guid, decimal> DistancesKmByVolunteer);

/// <summary>Strategy contract for scoring and ranking verified volunteers for a task (Strategy pattern).</summary>
public interface IVolunteerMatchingStrategy
{
    IReadOnlyList<VolunteerMatchDto> RankVolunteers(VolunteerMatchingContext context);
}

// ─── Maps & Application Service Contracts ───────────────────────────────────

/// <summary>Maps integration service supporting geocoding, reverse geocoding, and routing with fallback.</summary>
public interface IMapService
{
    Task<GeoLocationDto?> GeocodeAsync(string query, CancellationToken ct = default);
    Task<GeoLocationDto?> ReverseGeocodeAsync(decimal lat, decimal lng, CancellationToken ct = default);
    Task<RouteResultDto> GetRouteAsync(decimal fromLat, decimal fromLng, decimal toLat, decimal toLng, CancellationToken ct = default);
}

/// <summary>Application service for map service areas and operational area demand-vs-shelter coverage.</summary>
public interface IMapCoverageService
{
    Task<IReadOnlyList<ServiceAreaDto>> GetServiceAreasAsync(Guid? crisisEventId, CancellationToken ct = default);
    Task<IReadOnlyList<AreaCoverageDto>> GetCoverageAsync(Guid? crisisEventId, CancellationToken ct = default);
}

/// <summary>Application service for Shelter management, allocation, occupancy, matching, and resource requests.</summary>
public interface IShelterService
{
    Task<PagedResult<ShelterDto>> ListAsync(ShelterFilterQuery query, bool isAuthenticated, CancellationToken ct = default);
    Task<ShelterDto> GetByIdAsync(Guid id, bool isAuthenticated, CancellationToken ct = default);
    Task<ShelterDto> CreateAsync(Guid actorId, CreateShelterRequest req, string? ip, CancellationToken ct = default);
    Task<ShelterDto> UpdateAsync(Guid actorId, Guid id, UpdateShelterRequest req, string? ip, CancellationToken ct = default);
    Task DeleteAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);

    Task<IReadOnlyList<ShelterFacilityDto>> ListFacilitiesAsync(Guid shelterId, CancellationToken ct = default);
    Task<ShelterFacilityDto> UpsertFacilityAsync(Guid actorId, Guid shelterId, UpsertShelterFacilityRequest req, string? ip, CancellationToken ct = default);
    Task DeleteFacilityAsync(Guid actorId, Guid shelterId, Guid facilityId, string? ip, CancellationToken ct = default);

    Task<IReadOnlyList<ShelterAllocationDto>> ListAllocationsAsync(Guid actorId, Guid shelterId, CancellationToken ct = default);
    Task<ShelterAllocationDto> AllocateAsync(Guid actorId, Guid shelterId, AllocateShelterRequest req, string? ip, CancellationToken ct = default);
    Task<ShelterDto> CheckInAsync(Guid actorId, Guid shelterId, CheckInShelterRequest req, string? ip, CancellationToken ct = default);
    Task<ShelterDto> CheckOutAsync(Guid actorId, Guid shelterId, CheckOutShelterRequest req, string? ip, CancellationToken ct = default);

    Task<ShelterRecommendationResponseDto> RecommendAsync(Guid actorId, Guid requestId, string? ip, CancellationToken ct = default);
    Task<ShelterResourceRequestDto> RequestExtraResourcesAsync(Guid actorId, Guid shelterId, RequestExtraShelterResourcesRequest req, string? ip, CancellationToken ct = default);
}

/// <summary>Application service for Volunteer registration, verification, tasks, assignments, matching, and mobilization.</summary>
public interface IVolunteerService
{
    Task<PagedResult<VolunteerDto>> ListAsync(VolunteerFilterQuery query, CancellationToken ct = default);
    Task<VolunteerDto> GetByIdAsync(Guid actorId, Guid id, CancellationToken ct = default);
    Task<VolunteerDto> GetMineAsync(Guid actorId, CancellationToken ct = default);
    Task<VolunteerDto> RegisterAsync(Guid actorId, RegisterVolunteerRequest req, string? ip, CancellationToken ct = default);
    Task<VolunteerDto> UpdateSkillsAsync(Guid actorId, Guid volunteerId, UpdateVolunteerSkillsRequest req, string? ip, CancellationToken ct = default);
    Task<VolunteerDto> UpdateAvailabilityAsync(Guid actorId, Guid volunteerId, UpdateVolunteerAvailabilityRequest req, string? ip, CancellationToken ct = default);
    Task<VolunteerDto> VerifyAsync(Guid actorId, Guid volunteerId, VerifyVolunteerRequest req, string? ip, CancellationToken ct = default);

    Task<PagedResult<VolunteerTaskDto>> ListTasksAsync(VolunteerTaskFilterQuery query, CancellationToken ct = default);
    Task<PagedResult<VolunteerTaskDto>> ListMyTasksAsync(Guid actorId, VolunteerTaskFilterQuery query, CancellationToken ct = default);
    Task<VolunteerTaskDto> GetTaskByIdAsync(Guid actorId, Guid taskId, CancellationToken ct = default);
    Task<VolunteerTaskDto> CreateTaskAsync(Guid actorId, CreateVolunteerTaskRequest req, string? ip, CancellationToken ct = default);
    Task<VolunteerTaskDto> CreateAndAssignTaskAsync(Guid actorId, Guid volunteerId, CreateVolunteerTaskRequest req, string? ip, CancellationToken ct = default);
    Task<VolunteerTaskDto> UpdateTaskAsync(Guid actorId, Guid taskId, UpdateVolunteerTaskRequest req, string? ip, CancellationToken ct = default);
    Task DeleteTaskAsync(Guid actorId, Guid taskId, string? ip, CancellationToken ct = default);
    Task<VolunteerTaskDto> UpdateTaskStatusAsync(Guid actorId, Guid taskId, UpdateTaskStatusRequest req, string? ip, CancellationToken ct = default);

    Task<IReadOnlyList<TaskAssignmentDto>> ListTaskAssignmentsAsync(Guid actorId, Guid taskId, CancellationToken ct = default);
    Task<TaskAssignmentDto> OfferAssignmentAsync(Guid actorId, Guid taskId, OfferTaskAssignmentRequest req, string? ip, CancellationToken ct = default);
    Task<TaskAssignmentDto> AcceptAssignmentAsync(Guid actorId, Guid assignmentId, string? ip, CancellationToken ct = default);
    Task<TaskAssignmentDto> DeclineAssignmentAsync(Guid actorId, Guid assignmentId, string? ip, CancellationToken ct = default);
    Task<TaskAssignmentDto> CompleteAssignmentAsync(Guid actorId, Guid assignmentId, CompleteTaskAssignmentRequest req, string? ip, CancellationToken ct = default);

    Task<VolunteerMatchResponseDto> MatchAsync(Guid actorId, Guid taskId, string? ip, CancellationToken ct = default);
    Task<TaskAssignmentDto> ApproveMatchAsync(Guid actorId, Guid recommendationId, ApproveVolunteerMatchRequest? req, string? ip, CancellationToken ct = default);
    Task<MobilizationCommunicationDto> MobilizeAsync(Guid actorId, MobilizeVolunteersRequest req, string? ip, CancellationToken ct = default);

    // Volunteer Workplace (signed-in volunteer)
    Task<VolunteerOnlineStatusDto> GetMyOnlineStatusAsync(Guid actorId, CancellationToken ct = default);
    Task<VolunteerOnlineStatusDto> SetMyOnlineStatusAsync(Guid actorId, UpdateVolunteerOnlineStatusRequest req, string? ip, CancellationToken ct = default);
    Task<VolunteerOpportunitiesDto> ListMyOpportunitiesAsync(Guid actorId, CancellationToken ct = default);
    Task<MyVolunteerAssignmentDto> AcceptOpportunityAsync(Guid actorId, Guid taskId, string? ip, CancellationToken ct = default);
    Task DeclineOpportunityAsync(Guid actorId, Guid taskId, string? ip, CancellationToken ct = default);
    Task<IReadOnlyList<MyVolunteerAssignmentDto>> ListMyAssignmentsAsync(Guid actorId, CancellationToken ct = default);
}
