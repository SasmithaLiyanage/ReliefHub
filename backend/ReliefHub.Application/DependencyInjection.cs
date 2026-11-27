using Microsoft.Extensions.DependencyInjection;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Application.Strategies;

namespace ReliefHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IUserAdminService, UserAdminService>();

        // Module D: Shelters, Volunteers, Maps Coverage, Strategies, Factory & Observer
        services.AddSingleton<IOutboxEventFactory, OutboxEventFactory>();
        services.AddScoped<IDomainEventObserver, OutboxDomainEventObserver>();
        services.AddScoped<IDomainEventPublisher, DomainEventPublisher>();

        services.AddScoped<IShelterMatchingStrategy, ShelterMatchingStrategy>();
        services.AddScoped<IVolunteerMatchingStrategy, VolunteerMatchingStrategy>();

        services.AddScoped<IShelterService, ShelterService>();
        services.AddScoped<IVolunteerService, VolunteerService>();
        services.AddScoped<IMapCoverageService, MapCoverageService>();
        return services;
    }
}
