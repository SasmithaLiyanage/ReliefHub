using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Polly.Timeout;
using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;
using ReliefHub.Infrastructure.Persistence;
using ReliefHub.Infrastructure.Repositories;
using ReliefHub.Infrastructure.Services;
using ReliefHub.Infrastructure.Services.Email;

namespace ReliefHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(config.GetConnectionString("Default")));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.Configure<JwtOptions>(config.GetSection("Jwt"));
        services.AddSingleton<ITokenService, TokenService>();

        // Module C: Logistics, Inventory, Allocations, Dispatches, Partner Requests & Scoring Config
        services.Configure<AllocationScoringOptions>(config.GetSection(AllocationScoringOptions.SectionName));
        services.Replace(ServiceDescriptor.Singleton(sp =>
            sp.GetRequiredService<IOptions<AllocationScoringOptions>>().Value.ToWeights()));

        services.AddScoped<ILogisticsContextRepository, LogisticsContextRepository>();
        services.AddScoped<IResourceTypeRepository, ResourceTypeRepository>();
        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        services.AddScoped<IInventoryRepository, InventoryRepository>();
        services.AddScoped<IResourceAllocationRepository, ResourceAllocationRepository>();
        services.AddScoped<IDispatchRecordRepository, DispatchRecordRepository>();
        services.AddScoped<IPartnerRequestRepository, PartnerRequestRepository>();

        // Shared Module B repositories consumed by Module C workflows (TryAdd avoids colliding with Module B registration)
        services.TryAddScoped<IAssistanceRequestRepository, AssistanceRequestRepository>();
        services.TryAddScoped<IRequestHistoryRepository, RequestHistoryRepository>();
        services.TryAddScoped<IHumanDecisionRepository, HumanDecisionRepository>();
        services.TryAddScoped<IRequestEvidenceRepository, RequestEvidenceRepository>();
        services.TryAddScoped<IDuplicateCandidateRepository, DuplicateCandidateRepository>();
        services.TryAddScoped<IAssistanceFeedbackRepository, AssistanceFeedbackRepository>();
        services.TryAddScoped<IAuditEventRepository, AuditEventRepository>();
        services.TryAddScoped<IFileStorageService, FileStorageService>();

        // Password reset + email (SMTP settings from env: SMTP_HOST, SMTP_PORT, SMTP_USERNAME, SMTP_PASSWORD, EMAIL_FROM)
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        var resetOptions = config.GetSection("PasswordReset").Get<PasswordResetOptions>() ?? new PasswordResetOptions();
        var frontendBaseUrl = config["FRONTEND_BASE_URL"];
        if (!string.IsNullOrWhiteSpace(frontendBaseUrl))
            resetOptions.FrontendBaseUrl = frontendBaseUrl.Trim();
        services.AddSingleton(resetOptions);
        services.AddSingleton(EmailOptions.FromConfiguration(config));
        services.AddScoped<IEmailTransport, SmtpEmailTransport>();
        services.AddSingleton<QueuedEmailSender>();
        services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<QueuedEmailSender>());
        services.AddHostedService<EmailDispatchWorker>();

        // Module D: Shelters, Volunteers, Outbox, RouteCache & Resilient Maps (HttpClient + Polly)
        services.AddScoped<IOutbox, OutboxService>();
        services.AddScoped<IShelterRepository, ShelterRepository>();
        services.AddScoped<IVolunteerRepository, VolunteerRepository>();
        services.AddScoped<IAiRecommendationRepository, AiRecommendationRepository>();
        services.AddScoped<IModuleDContextRepository, ModuleDContextRepository>();
        services.AddScoped<IRouteCacheRepository, RouteCacheRepository>();

        services.Configure<MapsOptions>(config.GetSection("Maps"));
        var timeoutSeconds = config.GetValue<int?>("Maps:RequestTimeoutSeconds") ?? 5;

        services.AddHttpClient<IMapService, ResilientMapService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(Math.Max(2, timeoutSeconds + 5));
        })
        .AddPolicyHandler(GetRetryPolicy())
        .AddPolicyHandler(GetCircuitBreakerPolicy())
        .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds))));

        // Module E: Donations, Notifications (Channels, Payment Gateway), Analytics & Admin
        services.AddScoped<IDonorRepository, DonorRepository>();
        services.AddScoped<ICampaignRepository, CampaignRepository>();
        services.AddScoped<IDonationRepository, DonationRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IAnnouncementRepository, AnnouncementRepository>();
        services.AddScoped<ICommunicationRepository, CommunicationRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();

        services.AddScoped<IPaymentGateway, SandboxPaymentGateway>();

        services.Configure<NotificationOptions>(config.GetSection("Notifications"));
        services.AddHttpClient<EmailNotificationChannel>();
        services.AddHttpClient<SmsNotificationChannel>();
        services.AddScoped<INotificationChannel>(sp => sp.GetRequiredService<EmailNotificationChannel>());
        services.AddScoped<INotificationChannel>(sp => sp.GetRequiredService<SmsNotificationChannel>());
        services.AddScoped<INotificationChannel, InAppNotificationChannel>();
        services.AddScoped<INotificationChannel, PushNotificationChannel>();

        // AI Provider (Google Gemini primary + deterministic RuleBasedAiProvider fallback)
        services.Configure<GeminiOptions>(config.GetSection(GeminiOptions.SectionName));
        services.AddSingleton<IAiRuntimeConfig, AiRuntimeConfig>();
        services.AddSingleton<IAiDiagnosticsService, AiDiagnosticsService>();
        services.AddSingleton<GeminiCircuitBreaker>();
        services.AddHttpClient<GeminiAiProvider>();
        services.AddSingleton<RuleBasedAiProvider>();
        services.AddScoped<IAiProvider>(sp =>
            new CompositeAiProvider(
                sp.GetRequiredService<GeminiAiProvider>(),
                sp.GetRequiredService<RuleBasedAiProvider>(),
                sp.GetService<ILogger<CompositeAiProvider>>()));

        // Background workers for transactional request AI outbox, hourly KPI snapshots, and notifications
        services.AddHostedService<OutboxBackgroundWorker>();
        services.AddHostedService<KpiSnapshotHostedService>();
        services.AddHostedService<NotificationWorkerHostedService>();

        return services;
    }

    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy() =>
        HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TimeoutRejectedException>()
            .WaitAndRetryAsync(2, attempt => TimeSpan.FromMilliseconds(200 * attempt));

    private static IAsyncPolicy<HttpResponseMessage> GetCircuitBreakerPolicy() =>
        HttpPolicyExtensions
            .HandleTransientHttpError()
            .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));
}
