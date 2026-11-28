using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Notifications;
using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Allocation;

public class NotificationHandlerTests
{
    private sealed class Setup
    {
        public InMemoryRepository<AssistanceRequest> Requests { get; } = new();
        public InMemoryRepository<User> Users { get; } = new();
        public InMemoryRepository<Notification> Notifications { get; } = new();
        public FakeChannel InApp { get; } = new(NotificationChannel.InApp);
        public FakeChannel Email { get; } = new(NotificationChannel.Email);
        public FakeUnitOfWork Uow { get; } = new();
        public User Citizen { get; } = new() { Email = "citizen@demo.local", FullName = "Citizen" };
        public AssistanceRequest Request { get; }
        public NotificationHandler Handler { get; }

        public Setup()
        {
            Users.Items.Add(Citizen);
            Request = new AssistanceRequest(Guid.NewGuid(), Citizen.Id, RequestCategory.Food, UrgencyLevel.High,
                "Four people have had no food since yesterday.", null, null, null, 4);
            Requests.Items.Add(Request);
            Handler = new NotificationHandler(Requests, Users, Notifications, new FakeChannelFactory(InApp, Email), Uow);
        }

        public string Payload(string eventName) => $"{{\"requestId\":\"{Request.Id}\",\"event\":\"{eventName}\"}}";
    }

    [Fact]
    public async Task A_message_is_stored_and_sent_on_every_available_channel()
    {
        var s = new Setup();

        await s.Handler.HandleAsync(s.Payload("Approved"));

        Assert.Equal(2, s.Notifications.Items.Count);
        Assert.All(s.Notifications.Items, n => Assert.Equal(NotificationStatus.Sent, n.Status));
        Assert.Equal("citizen@demo.local", Assert.Single(s.Email.Recipients));
        Assert.Equal(s.Citizen.Id.ToString(), Assert.Single(s.InApp.Recipients));
    }

    [Fact]
    public async Task A_channel_that_is_not_set_up_is_skipped_not_failed()
    {
        var s = new Setup();
        s.Email.IsAvailable = false;

        await s.Handler.HandleAsync(s.Payload("Approved"));

        var email = s.Notifications.Items.Single(n => n.Channel == NotificationChannel.Email);
        Assert.Equal(NotificationStatus.Skipped, email.Status);
        Assert.Empty(s.Email.Recipients);
        Assert.Equal(NotificationStatus.Sent, s.Notifications.Items.Single(n => n.Channel == NotificationChannel.InApp).Status);
    }

    [Fact]
    public async Task Handling_the_same_event_twice_does_not_notify_twice()
    {
        var s = new Setup();

        await s.Handler.HandleAsync(s.Payload("Approved"));
        await s.Handler.HandleAsync(s.Payload("Approved"));

        Assert.Equal(2, s.Notifications.Items.Count);
        Assert.Single(s.Email.Recipients);
        Assert.Single(s.InApp.Recipients);
    }

    [Fact]
    public async Task A_failed_send_is_recorded_then_retried_without_sending_anything_twice()
    {
        var s = new Setup();
        s.Email.Fail = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Handler.HandleAsync(s.Payload("Assigned")));
        var email = s.Notifications.Items.Single(n => n.Channel == NotificationChannel.Email);
        Assert.Equal(NotificationStatus.Failed, email.Status);
        Assert.Equal(1, email.Attempts);
        Assert.Equal(NotificationStatus.Sent, s.Notifications.Items.Single(n => n.Channel == NotificationChannel.InApp).Status);

        s.Email.Fail = false; // the mail server is back
        await s.Handler.HandleAsync(s.Payload("Assigned"));

        Assert.Equal(2, s.Notifications.Items.Count);
        Assert.Equal(NotificationStatus.Sent, email.Status);
        Assert.Single(s.Email.Recipients);
        Assert.Single(s.InApp.Recipients);
    }

    [Fact]
    public async Task Different_events_for_the_same_request_each_get_their_own_message()
    {
        var s = new Setup();

        await s.Handler.HandleAsync(s.Payload("Approved"));
        await s.Handler.HandleAsync(s.Payload("Fulfilled"));

        Assert.Equal(4, s.Notifications.Items.Count);
    }

    [Fact]
    public void An_unknown_event_has_no_message()
    {
        var request = new AssistanceRequest(Guid.NewGuid(), Guid.NewGuid(), RequestCategory.Food, UrgencyLevel.Low,
            "Some help please", null, null, null);

        Assert.Throws<InvalidOperationException>(() => NotificationTemplates.Build("Nonsense", request));
        Assert.Contains("approved", NotificationTemplates.Build(RequestEvents.Approved, request).Subject);
    }
}

public class DecisionNotificationTests
{
    private static readonly string[] CaseManager = { Permissions.AiDecide };

    [Fact]
    public async Task Approving_queues_an_approved_message_for_the_person()
    {
        var f = new RequestFlowFixture();
        var (_, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Approved));

        Assert.Contains("Approved", Assert.Single(f.Outbox.Items).PayloadJson);
    }

    [Fact]
    public async Task Rejecting_queues_a_not_accepted_message()
    {
        var f = new RequestFlowFixture();
        var (_, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id,
            new DecideRecommendationDto(DecisionAction.Rejected, "Test message"));

        Assert.Contains("Rejected", Assert.Single(f.Outbox.Items).PayloadJson);
    }

    [Fact]
    public async Task Marking_a_duplicate_queues_a_combined_message()
    {
        var f = new RequestFlowFixture();
        var original = f.AddRequest(RequestCategory.Food, UrgencyLevel.Low, "Four people need food.");
        var (_, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id,
            new DecideRecommendationDto(DecisionAction.Modified, "Same household", DuplicateOfRequestId: original.Id));

        Assert.Contains("Duplicate", Assert.Single(f.Outbox.Items).PayloadJson);
    }

    [Fact]
    public async Task Deferring_tells_the_person_nothing()
    {
        var f = new RequestFlowFixture();
        var (_, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Deferred));

        Assert.Empty(f.Outbox.Items);
    }
}
