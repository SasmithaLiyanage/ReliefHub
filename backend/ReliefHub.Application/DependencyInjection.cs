using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Application.Services.Logistics;
using ReliefHub.Application.Services.Notifications;
using ReliefHub.Application.Services.Requests;
using ReliefHub.Application.Strategies;

namespace ReliefHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IUserAdminService, UserAdminService>();

        // Module B: Assistance Requests, Triage, AI Decisions, Duplicate Detection & State Machine
        services.AddScoped<IRequestStateMachine, RequestStateMachine>();
        services.AddScoped<IPriorityScoringStrategy, PriorityScoringStrategy>();
        services.AddScoped<IDuplicateDetector, DuplicateDetector>();
        services.AddScoped<IAssistanceRequestService, AssistanceRequestService>();
        services.AddScoped<IAiDecisionService, AiDecisionService>();

        // Module C: Resource & Logistics Management, Allocation Strategy & Shortage Resolution
        services.TryAddSingleton(new AllocationScoringWeights());
        services.AddScoped<IAllocationStrategy, MultiConstraintAllocationStrategy>();
        services.AddScoped<ShortageResolver>();

        services.AddScoped<IResourceTypeService, ResourceTypeService>();
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IAllocationService, AllocationService>();
        services.AddScoped<IDispatchService, DispatchService>();
        services.AddScoped<IPartnerRequestService, PartnerRequestService>();
        services.AddScoped<ILogisticsSummaryService, LogisticsSummaryService>();

        // Module D: Shelters, Volunteers, Maps Coverage, Strategies, Factory & Observer
        services.AddSingleton<IOutboxEventFactory, OutboxEventFactory>();
        services.AddScoped<IDomainEventObserver, OutboxDomainEventObserver>();
        services.AddScoped<IDomainEventPublisher, DomainEventPublisher>();

        services.AddScoped<IShelterMatchingStrategy, ShelterMatchingStrategy>();
        services.AddScoped<IVolunteerMatchingStrategy, VolunteerMatchingStrategy>();

        services.AddScoped<IShelterService, ShelterService>();
        services.AddScoped<IVolunteerService, VolunteerService>();
        services.AddScoped<IMapCoverageService, MapCoverageService>();

        // Module E: Donations, Notifications, Analytics & Admin
        services.AddScoped<IDonationFlaggingStrategy, DonationFlaggingStrategy>();
        services.AddScoped<IDonationService, DonationService>();

        services.AddSingleton<INotificationCircuitBreaker, NotificationCircuitBreaker>();
        services.AddScoped<INotificationChannelFactory, NotificationChannelFactory>();
        services.AddScoped<INotificationTemplateService, NotificationTemplateService>();
        services.AddScoped<INotificationService, NotificationService>();

        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IAdminService, AdminService>();

        return services;
    }
}
