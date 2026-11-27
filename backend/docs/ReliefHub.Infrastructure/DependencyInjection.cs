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
