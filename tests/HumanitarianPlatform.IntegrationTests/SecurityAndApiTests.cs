using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HumanitarianPlatform.IntegrationTests;

/// <summary>Sign-in, role-based access and error handling, checked through the real API.</summary>
[Collection("api")]
public class SecurityAndApiTests
{
    private readonly ApiFactory _api;

    public SecurityAndApiTests(ApiFactory api) => _api = api;

    [Fact]
    public async Task The_health_endpoint_is_open()
    {
        var response = await _api.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Signing_in_returns_a_token_with_the_roles_and_permissions()
    {
        var response = await _api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = "coordinator@demo.local", password = ApiFactory.DemoPassword });
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("accessToken").GetString()));
        var user = json.GetProperty("user");
        Assert.Contains("EmergencyCoordinator", user.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Contains("ai.decide.critical", user.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task A_wrong_password_is_refused_and_the_attempt_is_audited()
    {
        var response = await _api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = "coordinator@demo.local", password = "not the password" });
        var coordinator = await _api.ClientAsync("coordinator@demo.local");
        var audit = await coordinator.GetFromJsonAsync<JsonElement>("/api/audit?take=50");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("auth.login.failed", audit.EnumerateArray().Select(e => e.GetProperty("action").GetString()));
    }

    [Fact]
    public async Task Registering_creates_an_affected_person_and_a_second_attempt_conflicts()
    {
        var client = _api.CreateClient();
        var body = new { email = $"person.{Guid.NewGuid():N}@example.org", password = "Str0ngPass", fullName = "Test Person" };

        var weak = await client.PostAsJsonAsync("/api/auth/register", new { body.email, password = "weak", body.fullName });
        var created = await client.PostAsJsonAsync("/api/auth/register", body);
        var again = await client.PostAsJsonAsync("/api/auth/register", body);

        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/audit")]
    [InlineData("/api/requests/mine")]
    [InlineData("/api/notifications/mine")]
    [InlineData("/api/metrics")]
    [InlineData("/api/stock")]
    [InlineData("/api/shelters/public")]
    [InlineData("/api/volunteers")]
    [InlineData("/api/donations")]
    [InlineData("/api/crises")]
    [InlineData("/api/admin/users")]
    public async Task Without_a_token_protected_endpoints_answer_401(string path)
    {
        var response = await _api.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("affected@demo.local", "/api/audit", 403)]
    [InlineData("coordinator@demo.local", "/api/audit", 200)]
    [InlineData("affected@demo.local", "/api/requests/review-queue", 403)]
    [InlineData("casemanager@demo.local", "/api/requests/review-queue", 200)]
    [InlineData("affected@demo.local", "/api/metrics", 403)]
    [InlineData("coordinator@demo.local", "/api/metrics", 200)]
    [InlineData("affected@demo.local", "/api/stock", 403)]
    [InlineData("logistics@demo.local", "/api/stock", 200)]
    [InlineData("logistics@demo.local", "/api/shelters", 403)]
    [InlineData("shelter@demo.local", "/api/shelters", 200)]
    [InlineData("coordinator@demo.local", "/api/volunteers", 403)]
    [InlineData("volunteer@demo.local", "/api/volunteers", 200)]
    [InlineData("volunteer@demo.local", "/api/donations/summary", 403)]
    [InlineData("donor@demo.local", "/api/donations/summary", 200)]
    [InlineData("casemanager@demo.local", "/api/crises", 403)]
    [InlineData("coordinator@demo.local", "/api/crises", 200)]
    [InlineData("coordinator@demo.local", "/api/admin/users", 403)]
    [InlineData("admin@demo.local", "/api/admin/users", 200)]
    [InlineData("affected@demo.local", "/api/shelters/public", 200)]
    public async Task Each_role_reaches_only_what_it_should(string email, string path, int expected)
    {
        var client = await _api.ClientAsync(email);

        var response = await client.GetAsync(path);

        Assert.Equal(expected, (int)response.StatusCode);
    }

    [Fact]
    public async Task A_request_without_a_description_is_rejected_with_field_errors()
    {
        var affected = await _api.ClientAsync("affected@demo.local");

        var response = await affected.PostAsJsonAsync("/api/requests",
            new { category = "Food", declaredUrgency = "Low", description = "", peopleAffected = 1 });
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task An_unknown_request_is_a_404_problem_response()
    {
        var coordinator = await _api.ClientAsync("coordinator@demo.local");

        var response = await coordinator.GetAsync($"/api/requests/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_person_cannot_read_someone_elses_request()
    {
        var coordinator = await _api.ClientAsync("coordinator@demo.local");
        var queue = await coordinator.GetFromJsonAsync<JsonElement>("/api/requests/review-queue");
        var someoneElsesRequest = queue.EnumerateArray().FirstOrDefault();
        if (someoneElsesRequest.ValueKind == JsonValueKind.Undefined) return; // nothing waiting yet

        var stranger = _api.CreateClient();
        var register = await stranger.PostAsJsonAsync("/api/auth/register",
            new { email = $"stranger.{Guid.NewGuid():N}@example.org", password = "Str0ngPass", fullName = "Stranger" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var login = await stranger.PostAsJsonAsync("/api/auth/login", new { email = (await register.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("email").GetString(), password = "Str0ngPass" });
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        stranger.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await stranger.GetAsync($"/api/requests/{someoneElsesRequest.GetProperty("requestId").GetGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Demo_data_includes_shelters_stock_volunteers_and_a_campaign()
    {
        var shelters = await (await _api.ClientAsync("affected@demo.local")).GetFromJsonAsync<JsonElement>("/api/shelters/public");
        var stock = await (await _api.ClientAsync("logistics@demo.local")).GetFromJsonAsync<JsonElement>("/api/stock");
        var volunteers = await (await _api.ClientAsync("volunteer@demo.local")).GetFromJsonAsync<JsonElement>("/api/volunteers");
        var donations = await (await _api.ClientAsync("donor@demo.local")).GetFromJsonAsync<JsonElement>("/api/donations/summary");

        Assert.True(shelters.GetArrayLength() >= 1);
        Assert.True(stock.GetArrayLength() >= 1);
        Assert.True(volunteers.GetArrayLength() >= 4);
        Assert.True(donations.GetProperty("campaigns").GetArrayLength() >= 1);
    }
}
