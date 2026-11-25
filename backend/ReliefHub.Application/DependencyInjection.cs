using Microsoft.Extensions.DependencyInjection;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Application.Services.Requests;

namespace ReliefHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<IRequestStateMachine, RequestStateMachine>();
        services.AddScoped<IPriorityScoringStrategy, PriorityScoringStrategy>();
        services.AddScoped<IDuplicateDetector, DuplicateDetector>();
        services.AddScoped<IAssistanceRequestService, AssistanceRequestService>();
        services.AddScoped<IAiDecisionService, AiDecisionService>();
        return services;
    }
}
