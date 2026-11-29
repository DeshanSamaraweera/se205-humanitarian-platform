using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.IntegrationTests;

/// <summary>
/// Starts the real API in memory against a separate SQL Server LocalDB database, rebuilt from scratch for each
/// test run and filled with the demo data. The background worker runs too, so assessments and notifications are
/// produced exactly as in the running system. Needs SQL Server LocalDB, which comes with Visual Studio.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string ConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=HumanitarianPlatform_IntegrationTests;Trusted_Connection=True;TrustServerCertificate=True";

    public const string DemoPassword = "Demo@2026!";

    private readonly ConcurrentDictionary<string, string> _tokens = new();

    public ApiFactory()
    {
        // Environment variables are read when the host is created, before the application reads its own settings.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", ConnectionString);
        Environment.SetEnvironmentVariable("Seed__DemoData", "true");
        Environment.SetEnvironmentVariable("Mapping__Provider", "None");                // no internet needed
        Environment.SetEnvironmentVariable("RateLimiting__AuthPermitLimit", "10000");  // many sign-ins in a few seconds

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options;
        using var db = new AppDbContext(options);
        db.Database.EnsureDeleted();
        db.Database.EnsureCreated();
    }

    /// <summary>A client signed in as a demo account. Tokens are reused, so each account signs in once.</summary>
    public async Task<HttpClient> ClientAsync(string email)
    {
        var client = CreateClient();
        if (!_tokens.TryGetValue(email, out var token))
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = DemoPassword });
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            token = json.GetProperty("accessToken").GetString()!;
            _tokens[email] = token;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory> { }

/// <summary>Waits for something the background worker does, such as the assessment of a new request.</summary>
public static class Poll
{
    public static async Task<T> UntilAsync<T>(Func<Task<(bool Done, T Value)>> probe, string what, int seconds = 45)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            var (done, value) = await probe();
            if (done) return value;
            await Task.Delay(500);
        }

        throw new TimeoutException($"Waited {seconds} seconds for {what}.");
    }
}
