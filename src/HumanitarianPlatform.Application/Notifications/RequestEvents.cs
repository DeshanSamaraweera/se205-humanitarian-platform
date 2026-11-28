using System.Text.Json;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Notifications;

/// <summary>The moments the person who asked for help is told about.</summary>
public static class RequestEvents
{
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Duplicate = "Duplicate";
    public const string Assigned = "Assigned";
    public const string Fulfilled = "Fulfilled";

    /// <summary>The outbox message that makes sure the person hears about <paramref name="eventName"/>.</summary>
    public static OutboxMessage Notification(Guid requestId, string eventName)
        => new(OutboxTypes.RequestNotification, JsonSerializer.Serialize(new { requestId, @event = eventName }));
}
