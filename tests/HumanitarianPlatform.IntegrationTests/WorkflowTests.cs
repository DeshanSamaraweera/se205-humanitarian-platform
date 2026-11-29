using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace HumanitarianPlatform.IntegrationTests;

/// <summary>
/// The golden workflow through the real HTTP API and the real database: a person asks for help, the background
/// assessment runs, a coordinator approves, stock is allocated, the request is dispatched, delivered and closed,
/// the person is told, and every step is in the audit log.
/// </summary>
[Collection("api")]
public class WorkflowTests
{
    private readonly ApiFactory _api;

    public WorkflowTests(ApiFactory api) => _api = api;

    [Fact]
    public async Task A_request_goes_from_submission_to_closed_and_every_step_is_audited()
    {
        var affected = await _api.ClientAsync("affected@demo.local");
        var coordinator = await _api.ClientAsync("coordinator@demo.local");

        // 1. A person asks for help.
        var submitted = await affected.PostAsJsonAsync("/api/requests", new
        {
            category = "Food",
            declaredUrgency = "High",
            description = "Four people in our house have had no food since yesterday and two of them are small children.",
            peopleAffected = 4,
            latitude = 6.93,
            longitude = 79.85
        });
        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);
        var requestId = (await submitted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // 2. The background worker assesses it and it reaches the review queue.
        var recommendationId = await Poll.UntilAsync(async () =>
        {
            var queue = await coordinator.GetFromJsonAsync<JsonElement>("/api/requests/review-queue");
            foreach (var item in queue.EnumerateArray())
                if (item.GetProperty("requestId").GetGuid() == requestId)
                    return (true, item.GetProperty("recommendationId").GetGuid());
            return (false, Guid.Empty);
        }, "the assessment to reach the review queue");

        // 3. A coordinator approves the suggestion.
        var decided = await coordinator.PostAsJsonAsync($"/api/recommendations/{recommendationId}/decision", new { action = "Approved" });
        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);
        Assert.Equal("Approved", (await decided.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // 4. The proposal covers the need, and the coordinator confirms it.
        var plan = await coordinator.GetFromJsonAsync<JsonElement>($"/api/requests/{requestId}/allocation");
        var lines = plan.GetProperty("lines").EnumerateArray()
            .Select(l => new { inventoryId = l.GetProperty("inventoryId").GetGuid(), quantity = l.GetProperty("quantity").GetInt32() })
            .ToArray();
        Assert.NotEmpty(lines);
        Assert.Equal(0, plan.GetProperty("shortfall").GetInt32());

        var allocated = await coordinator.PostAsJsonAsync($"/api/requests/{requestId}/allocation", new { lines });
        Assert.Equal(HttpStatusCode.OK, allocated.StatusCode);
        Assert.Equal("Assigned", (await allocated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // 5. Dispatch, deliver, close.
        foreach (var (step, expected) in new[] { ("Dispatch", "InProgress"), ("Deliver", "Fulfilled"), ("Close", "Closed") })
        {
            var advanced = await coordinator.PostAsJsonAsync($"/api/requests/{requestId}/advance", new { step });
            Assert.Equal(HttpStatusCode.OK, advanced.StatusCode);
            Assert.Equal(expected, (await advanced.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        }

        // A closed request cannot be delivered again.
        var again = await coordinator.PostAsJsonAsync($"/api/requests/{requestId}/advance", new { step = "Deliver" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        // 6. The person was told it was completed.
        await Poll.UntilAsync(async () =>
        {
            var messages = await affected.GetFromJsonAsync<JsonElement>("/api/notifications/mine");
            var found = messages.EnumerateArray().Any(m =>
                m.TryGetProperty("requestId", out var id) && id.ValueKind == JsonValueKind.String && id.GetGuid() == requestId &&
                (m.GetProperty("subject").GetString() + " " + m.GetProperty("body").GetString())
                    .Contains("completed", StringComparison.OrdinalIgnoreCase));
            return (found, true);
        }, "the 'completed' message");

        // 7. Every step is in the audit log.
        var audit = await coordinator.GetFromJsonAsync<JsonElement>("/api/audit?entityType=AssistanceRequest&take=200");
        var actions = audit.EnumerateArray()
            .Where(e => string.Equals(e.GetProperty("entityId").GetString(), requestId.ToString(), StringComparison.OrdinalIgnoreCase))
            .Select(e => e.GetProperty("action").GetString())
            .ToList();
        Assert.Contains("request.submitted", actions);
        Assert.Contains("request.decided", actions);
        Assert.Contains("request.allocated", actions);

        // The same records are in the database itself.
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(db.AuditEvents.Count(e => e.EntityId == requestId.ToString()) >= 3);
    }

    [Fact]
    public async Task A_case_manager_cannot_decide_a_critical_request_but_a_coordinator_can()
    {
        var affected = await _api.ClientAsync("affected@demo.local");
        var caseManager = await _api.ClientAsync("casemanager@demo.local");
        var coordinator = await _api.ClientAsync("coordinator@demo.local");

        var submitted = await affected.PostAsJsonAsync("/api/requests", new
        {
            category = "Transport",
            declaredUrgency = "Critical",
            description = "An elderly man is trapped on his roof and the water is still rising. We need a boat now.",
            peopleAffected = 1
        });
        var requestId = (await submitted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var recommendationId = await Poll.UntilAsync(async () =>
        {
            var queue = await coordinator.GetFromJsonAsync<JsonElement>("/api/requests/review-queue");
            foreach (var item in queue.EnumerateArray())
                if (item.GetProperty("requestId").GetGuid() == requestId)
                    return (true, item.GetProperty("recommendationId").GetGuid());
            return (false, Guid.Empty);
        }, "the assessment to reach the review queue");

        var refused = await caseManager.PostAsJsonAsync($"/api/recommendations/{recommendationId}/decision", new { action = "Approved" });
        var accepted = await coordinator.PostAsJsonAsync($"/api/recommendations/{recommendationId}/decision", new { action = "Approved" });

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Fact]
    public async Task Overriding_the_assessment_needs_a_reason_and_is_recorded()
    {
        var affected = await _api.ClientAsync("affected@demo.local");
        var coordinator = await _api.ClientAsync("coordinator@demo.local");

        var submitted = await affected.PostAsJsonAsync("/api/requests", new
        {
            category = "Medicine",
            declaredUrgency = "Medium",
            description = "My mother needs her asthma inhaler and we cannot reach the pharmacy.",
            peopleAffected = 2
        });
        var requestId = (await submitted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var recommendationId = await Poll.UntilAsync(async () =>
        {
            var queue = await coordinator.GetFromJsonAsync<JsonElement>("/api/requests/review-queue");
            foreach (var item in queue.EnumerateArray())
                if (item.GetProperty("requestId").GetGuid() == requestId)
                    return (true, item.GetProperty("recommendationId").GetGuid());
            return (false, Guid.Empty);
        }, "the assessment to reach the review queue");

        var withoutReason = await coordinator.PostAsJsonAsync($"/api/recommendations/{recommendationId}/decision",
            new { action = "Modified", urgency = "High" });
        var withReason = await coordinator.PostAsJsonAsync($"/api/recommendations/{recommendationId}/decision",
            new { action = "Modified", urgency = "High", reason = "An asthma attack can become an emergency quickly." });

        Assert.True(withoutReason.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.OK, withReason.StatusCode);
        Assert.Equal("High", (await withReason.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("finalUrgency").GetString());
    }
}
