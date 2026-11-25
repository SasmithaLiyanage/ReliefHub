using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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

        // Module B (Requests, AI Decision Support & HITL)
        services.AddScoped<IAssistanceRequestRepository, AssistanceRequestRepository>();
        services.AddScoped<IRequestEvidenceRepository, RequestEvidenceRepository>();
        services.AddScoped<IRequestHistoryRepository, RequestHistoryRepository>();
        services.AddScoped<IDuplicateCandidateRepository, DuplicateCandidateRepository>();
        services.AddScoped<IAiRecommendationRepository, AiRecommendationRepository>();
        services.AddScoped<IHumanDecisionRepository, HumanDecisionRepository>();
        services.AddScoped<IAssistanceFeedbackRepository, AssistanceFeedbackRepository>();
        services.AddScoped<IAuditEventRepository, AuditEventRepository>();
        services.AddScoped<IOutbox, OutboxService>();
        services.AddSingleton<IFileStorageService, FileStorageService>();
        services.AddSingleton(sp => new HttpClient());
        services.AddScoped<LlmAiProvider>();
        services.AddSingleton<RuleBasedAiProvider>();
        services.AddScoped<IAiProvider, CompositeAiProvider>();
        services.AddHostedService<OutboxBackgroundWorker>();

        return services;
    }
}
