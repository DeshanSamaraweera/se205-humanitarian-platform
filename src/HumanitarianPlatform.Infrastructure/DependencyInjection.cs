using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Infrastructure.Persistence;
using HumanitarianPlatform.Infrastructure.Security;
using HumanitarianPlatform.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<IAuditReader, AuditReader>();
        services.AddScoped<DbSeeder>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        return services;
    }
}
