using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Audit;
using HumanitarianPlatform.Application.Auth;
using HumanitarianPlatform.Application.Requests;
using Microsoft.Extensions.DependencyInjection;

namespace HumanitarianPlatform.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<AuditService>();
        services.AddScoped<RequestService>();
        services.AddScoped<DecisionService>();
        services.AddScoped<IOutboxMessageHandler, AssessmentService>();
        return services;
    }
}
