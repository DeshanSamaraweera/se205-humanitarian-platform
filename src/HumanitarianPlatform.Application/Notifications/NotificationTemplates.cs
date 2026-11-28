using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Notifications;

/// <summary>The words of each message. English only for now.</summary>
public static class NotificationTemplates
{
    public static (string Subject, string Body) Build(string eventName, AssistanceRequest request)
    {
        var need = request.Category switch
        {
            RequestCategory.Food => "food",
            RequestCategory.Water => "water",
            RequestCategory.Medicine => "medicine",
            RequestCategory.Shelter => "shelter",
            RequestCategory.Transport => "transport",
            RequestCategory.Accessibility => "mobility support",
            _ => "help"
        };

        return eventName switch
        {
            RequestEvents.Approved => (
                $"Your request for {need} was approved",
                "Your request has been reviewed and approved. We are now arranging help. You can follow it in the app."),
            RequestEvents.Rejected => (
                "Your request was not accepted",
                "We could not take your request forward. If you still need help, send a new request, or contact your local emergency services."),
            RequestEvents.Duplicate => (
                "Your request was combined with an earlier one",
                "We found an earlier request that covers the same need, so the two were combined. You do not need to send it again."),
            RequestEvents.Assigned => (
                "Help has been arranged",
                $"Help for your request for {need} has been assigned. We will tell you when it has been delivered."),
            RequestEvents.Fulfilled => (
                "Your request was completed",
                $"Help for your request for {need} has been delivered. If you still need something, send a new request."),
            _ => throw new InvalidOperationException($"Unknown notification event '{eventName}'.")
        };
    }
}
