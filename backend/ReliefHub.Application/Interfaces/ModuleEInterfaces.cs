using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Admin;
using ReliefHub.Application.DTOs.Analytics;
using ReliefHub.Application.DTOs.Donations;
using ReliefHub.Application.DTOs.Notifications;
using ReliefHub.Application.Events;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

// ─── Repository Contracts (Repository Pattern) ───────────────────────────────

/// <summary>Repository pattern: data access abstraction for Donor profiles.</summary>
public interface IDonorRepository
{
    Task<Donor?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Donor?> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Donor>> ListAsync(CancellationToken ct = default);
    Task AddAsync(Donor donor, CancellationToken ct = default);
}

/// <summary>Repository pattern: data access abstraction for fundraising Campaign entities.</summary>
public interface ICampaignRepository
{
    Task<Campaign?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Campaign>> ListAsync(CancellationToken ct = default);
    Task AddAsync(Campaign campaign, CancellationToken ct = default);
    void Remove(Campaign campaign);
}

/// <summary>Repository pattern: data access abstraction for Donations, DonationAllocations, and Expenditures.</summary>
public interface IDonationRepository
{
    Task<Donation?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Donation?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);
    Task<IReadOnlyList<Donation>> ListAsync(CancellationToken ct = default);
    Task AddAsync(Donation donation, CancellationToken ct = default);
    Task<int> CountRecentByDonorAsync(Guid donorId, DateTime sinceUtc, CancellationToken ct = default);

    Task<IReadOnlyList<DonationAllocation>> ListAllocationsAsync(Guid? donationId = null, Guid? crisisEventId = null, CancellationToken ct = default);
    Task<decimal> GetTotalAllocatedForDonationAsync(Guid donationId, CancellationToken ct = default);
    Task<decimal> GetTotalAllocatedForCampaignAsync(Guid campaignId, CancellationToken ct = default);
    Task AddAllocationAsync(DonationAllocation allocation, CancellationToken ct = default);

    Task<IReadOnlyList<Expenditure>> ListExpendituresAsync(Guid? campaignId = null, CancellationToken ct = default);
    Task<decimal> GetTotalSpentForCampaignAsync(Guid campaignId, CancellationToken ct = default);
    Task AddExpenditureAsync(Expenditure expenditure, CancellationToken ct = default);

    Task<ResourceAllocation?> GetResourceAllocationByIdAsync(Guid resourceAllocationId, CancellationToken ct = default);
}

/// <summary>Repository pattern: data access abstraction for idempotent Notification persistence and retry queries.</summary>
public interface INotificationRepository
{
    Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Notification>> ListByUserAsync(Guid userId, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid eventId, Guid recipientUserId, NotificationChannel channel, CancellationToken ct = default);
    Task<bool> TryInsertAsync(Notification notification, CancellationToken ct = default);
    Task UpdateAsync(Notification notification, CancellationToken ct = default);
    Task<IReadOnlyList<Notification>> ListPendingForRetryAsync(int maxAttempts, CancellationToken ct = default);
    Task<IReadOnlyList<Notification>> ListFailedAsync(int maxCount = 10, CancellationToken ct = default);
    Task<HouseholdProfile?> GetHouseholdByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<User>> ListActiveUsersAsync(CancellationToken ct = default);
}

/// <summary>Repository pattern: data access abstraction for EmergencyAnnouncement entities.</summary>
public interface IAnnouncementRepository
{
    Task<EmergencyAnnouncement?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<EmergencyAnnouncement>> ListAsync(CancellationToken ct = default);
    Task AddAsync(EmergencyAnnouncement announcement, CancellationToken ct = default);
    void Remove(EmergencyAnnouncement announcement);
}

/// <summary>Repository pattern: data access abstraction for CommunicationBatch and CommunicationTemplate entities.</summary>
public interface ICommunicationRepository
{
    Task<IReadOnlyList<CommunicationBatch>> ListBatchesAsync(CancellationToken ct = default);
    Task<CommunicationBatch?> GetBatchByIdAsync(Guid id, CancellationToken ct = default);
    Task AddBatchAsync(CommunicationBatch batch, CancellationToken ct = default);

    Task<IReadOnlyList<CommunicationTemplate>> ListTemplatesAsync(CancellationToken ct = default);
    Task<CommunicationTemplate?> GetTemplateByIdAsync(Guid id, CancellationToken ct = default);
    Task<CommunicationTemplate?> GetTemplateByNameAndLanguageAsync(string name, string language, CancellationToken ct = default);
}

/// <summary>Repository pattern: read/write abstraction for Analytics KPI snapshots and operational metrics.</summary>
public interface IAnalyticsRepository
{
    Task<IReadOnlyList<AssistanceRequest>> ListRequestsAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task<IReadOnlyList<InventoryItem>> ListInventoryItemsAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task<IReadOnlyList<ResourceType>> ListResourceTypesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ResourceAllocation>> ListResourceAllocationsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Shelter>> ListSheltersAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task<IReadOnlyList<AiRecommendation>> ListAiRecommendationsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<HumanDecision>> ListHumanDecisionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<KpiSnapshot>> ListSnapshotsAsync(string? metricName = null, Guid? crisisEventId = null, DateTime? sinceUtc = null, CancellationToken ct = default);
    Task AddSnapshotsAsync(IEnumerable<KpiSnapshot> snapshots, CancellationToken ct = default);
}

/// <summary>Repository pattern: data access abstraction for Admin audit, system health, crises, and organisations.</summary>
public interface IAdminRepository
{
    Task<(IReadOnlyList<AuditEvent> Items, int TotalCount)> ListAuditEventsAsync(AuditFilterQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<CrisisEvent>> ListCrisesAsync(CancellationToken ct = default);
    Task<CrisisEvent?> GetCrisisByIdAsync(Guid id, CancellationToken ct = default);
    Task AddCrisisAsync(CrisisEvent crisis, CancellationToken ct = default);
    void RemoveCrisis(CrisisEvent crisis);
    Task AddOperationalAreaAsync(OperationalArea area, CancellationToken ct = default);
    Task<IReadOnlyList<OperationalArea>> ListOperationalAreasAsync(CancellationToken ct = default);
    Task<bool> CrisisHasDependenciesAsync(Guid crisisEventId, CancellationToken ct = default);
    Task<Dictionary<Guid, (int Total, int Resolved)>> GetRequestTotalsByCrisisAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Organisation>> ListOrganisationsAsync(CancellationToken ct = default);
    Task<Organisation?> GetOrganisationByIdAsync(Guid id, CancellationToken ct = default);
    Task AddOrganisationAsync(Organisation organisation, CancellationToken ct = default);
    void RemoveOrganisation(Organisation organisation);
    Task<bool> OrganisationHasDependenciesAsync(Guid organisationId, CancellationToken ct = default);

    Task<(bool DbHealthy, int DbLatencyMs, int OutboxPendingCount, int OutboxFailedCount, IReadOnlyList<OutboxMessage> RecentOutboxFailures)> GetHealthSnapshotAsync(CancellationToken ct = default);
}

// ─── Gateway, Strategy & Factory Contracts ──────────────────────────────────

/// <summary>Payment gateway request payload for sandbox donation processing.</summary>
public record PaymentChargeRequest(
    Guid DonorId,
    Guid CampaignId,
    decimal Amount,
    string Currency,
    string? PaymentMethodToken,
    string IdempotencyKey);

/// <summary>Payment gateway authorization result.</summary>
public record PaymentChargeResult(bool Succeeded, string? PaymentReference, string? FailureReason);

/// <summary>Abstraction for monetary donation payment gateways (Strategy / Adapter pattern).</summary>
public interface IPaymentGateway
{
    Task<PaymentChargeResult> ChargeAsync(PaymentChargeRequest request, CancellationToken ct = default);
}

/// <summary>Evaluation result from donation/allocation suspicious activity flagging.</summary>
public record FlagEvaluationResult(bool IsFlagged, string? Reason);

/// <summary>Strategy pattern: evaluates donations and allocations for suspicious patterns (unusual amount, rapid repeats, mismatched totals).</summary>
public interface IDonationFlaggingStrategy
{
    FlagEvaluationResult EvaluateDonation(
        Donation candidate,
        decimal campaignTargetAmount,
        decimal campaignAverageMonetaryAmount,
        int recentDonationsByDonorCount,
        bool isAnonymousDonor);

    FlagEvaluationResult EvaluateAllocation(
        Donation donation,
        decimal alreadyAllocatedForDonation,
        decimal requestedAllocationAmount,
        decimal campaignTotalRaised,
        decimal campaignTotalAllocated,
        ResourceAllocation? linkedResourceAllocation);
}

/// <summary>Payload passed to a concrete notification delivery channel.</summary>
public record NotificationDispatchRequest(
    Guid NotificationId,
    Guid RecipientUserId,
    string? RecipientEmail,
    string? RecipientPhone,
    string Subject,
    string Body,
    string Language,
    NotificationType Severity,
    string? ActionUrl);

/// <summary>Result returned by an INotificationChannel implementation.</summary>
public record ChannelSendResult(bool Succeeded, string? ExternalMessageId = null, string? ErrorMessage = null);

/// <summary>Live health snapshot reported by a notification channel.</summary>
public record NotificationChannelHealth(
    string ServiceId,
    string ServiceName,
    string Status,
    int? ResponseTimeMs,
    string? FallbackMessage);

/// <summary>Strategy/Channel contract for delivering notifications over Email, SMS, InApp, or Push.</summary>
public interface INotificationChannel
{
    NotificationChannel Channel { get; }
    Task<ChannelSendResult> SendAsync(NotificationDispatchRequest request, CancellationToken ct = default);
    NotificationChannelHealth GetHealth();
}

/// <summary>Factory pattern: selects notification channels per user preference and resolves channel handlers.</summary>
public interface INotificationChannelFactory
{
    IReadOnlyList<NotificationChannel> SelectChannelsForUser(
        User user,
        HouseholdProfile? household,
        IReadOnlyList<NotificationChannel>? requestedChannels = null);

    INotificationChannel GetChannel(NotificationChannel channel);
    IReadOnlyList<INotificationChannel> GetAllChannels();
}

/// <summary>Rendered multilingual subject and body for a notification.</summary>
public record RenderedNotificationContent(string Subject, string Body, string Language, bool UsedAiTranslation);

/// <summary>Resolves multilingual templates (en, si, ta) with optional IAiProvider translation fallback.</summary>
public interface INotificationTemplateService
{
    Task<RenderedNotificationContent> RenderAsync(
        string templateKey,
        string? language,
        IReadOnlyDictionary<string, string> variables,
        CancellationToken ct = default);
}

/// <summary>Resilience circuit breaker tracking per-channel failure streaks.</summary>
public interface INotificationCircuitBreaker
{
    bool IsOpen(NotificationChannel channel);
    void RecordSuccess(NotificationChannel channel);
    void RecordFailure(NotificationChannel channel);
    DateTime? GetOpenUntilUtc(NotificationChannel channel);
}

/// <summary>Result of dispatching a notification for an event/user/channel.</summary>
public record NotificationDispatchOutcome(
    Guid? NotificationId,
    NotificationChannel Channel,
    NotificationStatus Status,
    int AttemptCount,
    string? LastError);

// ─── Application Service Contracts ──────────────────────────────────────────

/// <summary>Application service managing donors, campaigns, donations, allocations, expenditures, and transparency.</summary>
public interface IDonationService
{
    Task<DonorDto> RegisterDonorAsync(Guid actorId, RegisterDonorRequest req, string? ip, CancellationToken ct = default);
    Task<PagedResult<DonorDto>> ListDonorsAsync(string? search, int page, int pageSize, CancellationToken ct = default);

    Task<PagedResult<DonationCampaignDto>> ListCampaignsAsync(CampaignFilterQuery query, CancellationToken ct = default);
    Task<DonationCampaignDto> GetCampaignByIdAsync(Guid id, CancellationToken ct = default);
    Task<DonationCampaignDto> CreateCampaignAsync(Guid actorId, CreateCampaignRequest req, string? ip, CancellationToken ct = default);
    Task<DonationCampaignDto> UpdateCampaignAsync(Guid actorId, Guid id, UpdateCampaignRequest req, string? ip, CancellationToken ct = default);
    Task DeleteCampaignAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);

    Task<PagedResult<DonationDto>> ListDonationsAsync(DonationFilterQuery query, CancellationToken ct = default);
    Task<DonationDto> GetDonationByIdAsync(Guid id, CancellationToken ct = default);
    Task<DonationDto> CreateDonationAsync(Guid actorId, CreateDonationRequest req, string? idempotencyKey, string? ip, CancellationToken ct = default);
    Task<DonationDto> ReviewFlagAsync(Guid actorId, Guid donationId, ReviewDonationFlagRequest req, string? ip, CancellationToken ct = default);

    Task<PagedResult<DonationAllocationDto>> ListAllocationsAsync(Guid? donationId, Guid? crisisEventId, int page, int pageSize, CancellationToken ct = default);
    Task<DonationAllocationDto> AllocateDonationAsync(Guid actorId, Guid donationId, CreateDonationAllocationRequest req, string? ip, CancellationToken ct = default);

    Task<PagedResult<ExpenditureDto>> ListExpendituresAsync(Guid? campaignId, int page, int pageSize, CancellationToken ct = default);
    Task<ExpenditureDto> RecordExpenditureAsync(Guid actorId, Guid campaignId, CreateExpenditureRequest req, string? ip, CancellationToken ct = default);

    Task<CampaignTransparencyDto> GetCampaignTransparencyAsync(Guid campaignId, CancellationToken ct = default);
}

/// <summary>Application service managing resilient idempotent notifications, announcements, and communication broadcasts.</summary>
public interface INotificationService
{
    Task<PagedResult<AppNotificationDto>> ListMineAsync(Guid userId, NotificationFilterQuery query, CancellationToken ct = default);
    Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct = default);
    Task MarkAllReadAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<NotificationDispatchOutcome>> ProcessTriggerAsync(NotificationTriggerEvent trigger, CancellationToken ct = default);
    Task HandleDomainEventAsync(string eventType, string payloadJson, CancellationToken ct = default);
    Task<int> RetryPendingNotificationsAsync(CancellationToken ct = default);

    Task<PagedResult<EmergencyAnnouncementDto>> ListAnnouncementsAsync(AnnouncementFilterQuery query, CancellationToken ct = default);
    Task<EmergencyAnnouncementDto> GetAnnouncementByIdAsync(Guid id, CancellationToken ct = default);
    Task<EmergencyAnnouncementDto> CreateAnnouncementAsync(Guid actorId, CreateAnnouncementRequest req, string? ip, CancellationToken ct = default);
    Task<EmergencyAnnouncementDto> UpdateAnnouncementAsync(Guid actorId, Guid id, UpdateAnnouncementRequest req, string? ip, CancellationToken ct = default);
    Task DeleteAnnouncementAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);
    Task<EmergencyAnnouncementDto> PublishAnnouncementAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);

    Task<PagedResult<CommunicationDto>> ListCommunicationsAsync(CommunicationFilterQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<CommunicationTemplateDto>> ListTemplatesAsync(string? language = null, CancellationToken ct = default);
    Task<IReadOnlyList<CommunicationDto>> BroadcastAsync(Guid actorId, BroadcastCommunicationRequest req, string? idempotencyKey, string? ip, CancellationToken ct = default);
}

/// <summary>Application service computing operational KPIs, analytics overview, timeseries, forecasts, exports, and SitReps.</summary>
public interface IAnalyticsService
{
    Task<KpiDataDto> GetKpisAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task<AnalyticsOverviewDto> GetOverviewAsync(string range = "7d", Guid? crisisEventId = null, CancellationToken ct = default);
    Task<IReadOnlyList<TimeseriesPointDto>> GetTimeseriesAsync(string metric, Guid? crisisEventId = null, int days = 7, CancellationToken ct = default);
    Task<IReadOnlyList<DemandForecastDto>> GetForecastAsync(string? category = null, int horizonDays = 14, CancellationToken ct = default);
    Task<(byte[] Content, string FileName)> ExportCsvAsync(Guid? crisisEventId = null, CancellationToken ct = default);
    Task<SitrepResponseDto> GenerateSitrepAsync(Guid actorId, GenerateSitrepRequest req, string? ip, CancellationToken ct = default);
    Task CaptureHourlySnapshotsAsync(CancellationToken ct = default);
}

/// <summary>Application service managing admin audit logs, live system health, crisis events, and partner/relief organisations.</summary>
public interface IAdminService
{
    Task<PagedResult<AdminAuditEventDto>> ListAuditEventsAsync(AuditFilterQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<SystemServiceDto>> GetSystemHealthAsync(CancellationToken ct = default);

    Task<PagedResult<CrisisEventDto>> ListCrisisEventsAsync(CrisisFilterQuery query, CancellationToken ct = default);
    Task<CrisisEventDto> GetCrisisEventByIdAsync(Guid id, CancellationToken ct = default);
    Task<CrisisEventDto> CreateCrisisEventAsync(Guid actorId, CreateCrisisEventRequest req, string? ip, CancellationToken ct = default);
    Task<CrisisEventDto> UpdateCrisisEventAsync(Guid actorId, Guid id, UpdateCrisisEventRequest req, string? ip, CancellationToken ct = default);
    Task<CrisisEventDto> DeclareCrisisEventAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);
    Task<CrisisEventDto> CloseCrisisEventAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);
    Task DeleteCrisisEventAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);

    Task<PagedResult<OrganisationDto>> ListOrganisationsAsync(OrganisationFilterQuery query, CancellationToken ct = default);
    Task<OrganisationDto> GetOrganisationByIdAsync(Guid id, CancellationToken ct = default);
    Task<OrganisationDto> CreateOrganisationAsync(Guid actorId, CreateOrganisationRequest req, string? ip, CancellationToken ct = default);
    Task<OrganisationDto> UpdateOrganisationAsync(Guid actorId, Guid id, UpdateOrganisationRequest req, string? ip, CancellationToken ct = default);
    Task DeleteOrganisationAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default);
}
