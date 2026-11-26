using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Extensions.Http;
using Polly.Timeout;
using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;
using ReliefHub.Infrastructure.Persistence;
using ReliefHub.Infrastructure.Repositories;
using ReliefHub.Infrastructure.Services;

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

        // AI Provider (Strategy/Fallback) for optional multilingual translation and SitRep generation
        services.AddHttpClient<LlmAiProvider>();
        services.AddSingleton<RuleBasedAiProvider>();
        services.AddScoped<IAiProvider, CompositeAiProvider>();

        // Background workers for hourly KPI snapshots and notification outbox/retry dispatch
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
