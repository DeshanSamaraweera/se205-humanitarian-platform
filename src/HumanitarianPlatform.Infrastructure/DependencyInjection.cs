using System.Net.Http.Headers;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Ai;
using HumanitarianPlatform.Infrastructure.Ai;
using HumanitarianPlatform.Infrastructure.Notifications;
using HumanitarianPlatform.Infrastructure.Outbox;
using HumanitarianPlatform.Infrastructure.Persistence;
using HumanitarianPlatform.Infrastructure.Security;
using HumanitarianPlatform.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HumanitarianPlatform.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Composition root for infrastructure: everything is resolved through constructor injection.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
            config.GetConnectionString("Default"),
            sql => sql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)));

        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRequestQueries, RequestQueries>();
        services.AddScoped<IAllocationQueries, AllocationQueries>();
        services.AddScoped<INotificationQueries, NotificationQueries>();
        services.AddScoped<IMetricsQueries, MetricsQueries>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<IAuditReader, AuditReader>();
        services.AddScoped<DbSeeder>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();

        AddAiProvider(services, config);
        AddNotificationChannels(services, config);
        services.AddHostedService<OutboxProcessor>();
        return services;
    }

    // The built-in rules are the default. If an OpenAI-compatible service is configured (Ai:Provider,
    // Ai:BaseUrl, Ai:Model and the secret Ai:ApiKey), use it, and fall back to the rules whenever it fails.
    private static void AddAiProvider(IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<RuleBasedAiProvider>();

        var baseUrl = config["Ai:BaseUrl"];
        var apiKey = config["Ai:ApiKey"];
        var model = config["Ai:Model"];
        var external = string.Equals(config["Ai:Provider"], "OpenAiCompatible", StringComparison.OrdinalIgnoreCase)
                       && !string.IsNullOrWhiteSpace(baseUrl)
                       && !string.IsNullOrWhiteSpace(apiKey)
                       && !string.IsNullOrWhiteSpace(model);

        if (!external)
        {
            services.AddSingleton<IAiRecommendationProvider>(sp => sp.GetRequiredService<RuleBasedAiProvider>());
            return;
        }

        var settings = new AiSettings(baseUrl!, apiKey!, model!);
        services.AddSingleton(settings);
        services.AddHttpClient<ExternalAiProvider>(client =>
        {
            client.BaseAddress = new Uri(settings.BaseUrl.TrimEnd('/') + "/");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        }).AddStandardResilienceHandler();

        services.AddScoped<IAiRecommendationProvider>(sp => new FallbackAiProvider(
            sp.GetRequiredService<ExternalAiProvider>(),
            sp.GetRequiredService<RuleBasedAiProvider>(),
            sp.GetRequiredService<ILogger<FallbackAiProvider>>()));
    }

    // In-app messages always work. Email is used only when a mail server is set up (Email:Host, Email:Port,
    // Email:User, Email:Password, Email:From, Email:EnableSsl). Without one, email notifications are skipped.
    private static void AddNotificationChannels(IServiceCollection services, IConfiguration config)
    {
        EmailSettings? email = null;
        var host = config["Email:Host"];
        if (!string.IsNullOrWhiteSpace(host))
        {
            email = new EmailSettings(
                host,
                int.TryParse(config["Email:Port"], out var port) ? port : 587,
                config["Email:User"],
                config["Email:Password"],
                config["Email:From"] ?? "no-reply@aid.local",
                !string.Equals(config["Email:EnableSsl"], "false", StringComparison.OrdinalIgnoreCase));
        }

        services.AddSingleton<INotificationChannel, InAppChannel>();
        services.AddSingleton<INotificationChannel>(new SmtpEmailChannel(email));
        services.AddSingleton<INotificationChannelFactory, NotificationChannelFactory>();
    }
}
