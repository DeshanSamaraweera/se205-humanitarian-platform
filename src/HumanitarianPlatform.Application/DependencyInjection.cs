using HumanitarianPlatform.Application.Audit;
using HumanitarianPlatform.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace HumanitarianPlatform.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<AuditService>();
        return services;
    }
}
