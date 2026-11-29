using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Allocation;
using HumanitarianPlatform.Application.Audit;
using HumanitarianPlatform.Application.Auth;
using HumanitarianPlatform.Application.Notifications;
using HumanitarianPlatform.Application.Admin;
using HumanitarianPlatform.Application.Crises;
using HumanitarianPlatform.Application.Donations;
using HumanitarianPlatform.Application.Mapping;
using HumanitarianPlatform.Application.Reports;
using HumanitarianPlatform.Application.Shelters;
using HumanitarianPlatform.Application.Stock;
using HumanitarianPlatform.Application.Volunteers;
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
        services.AddScoped<IOutboxMessageHandler, NotificationHandler>();
        services.AddScoped<AllocationService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<MetricsService>();
        services.AddScoped<ShelterService>();
        services.AddScoped<StockService>();
        services.AddScoped<VolunteerService>();
        services.AddScoped<DonationService>();
        services.AddScoped<AdminService>();
        services.AddScoped<CrisisService>();
        services.AddSingleton<MappingState>();
        services.AddScoped<IMappingService, MappingService>();
        services.AddSingleton<IAllocationStrategy, MultiConstraintAllocationStrategy>();
        services.AddSingleton<NearestFirstAllocationStrategy>();
        return services;
    }
}
