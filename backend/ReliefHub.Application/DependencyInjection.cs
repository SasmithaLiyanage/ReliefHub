using Microsoft.Extensions.DependencyInjection;
using ReliefHub.Application.Services;

namespace ReliefHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        return services;
    }
}
