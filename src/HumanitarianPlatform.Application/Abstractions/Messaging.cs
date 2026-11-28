using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Abstractions;

// ---------- Outbox messages (Observer / Pub-Sub) ----------

/// <summary>
/// Handles one type of outbox message. The outbox delivers at least once, so handlers must be idempotent:
/// handling the same message twice must not do the work twice.
/// </summary>
public interface IOutboxMessageHandler
{
    string MessageType { get; }
    Task HandleAsync(string payloadJson, CancellationToken ct = default);
}

// ---------- Notification channels (Factory pattern) ----------

public interface INotificationChannel
{
    NotificationChannel Channel { get; }
    /// <summary>False when the channel is not set up (for example no mail server), so messages are skipped, not failed.</summary>
    bool IsAvailable { get; }
    Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default);
}

public interface INotificationChannelFactory
{
    INotificationChannel Create(NotificationChannel channel);
}

// ---------- Cross-cutting ----------

public interface ICurrentUser
{
    Guid? UserId { get; }
    bool IsAuthenticated { get; }
    /// <summary>Used for authorisation checks inside business logic, not only at the API edge.</summary>
    bool HasPermission(string permission);
}

/// <summary>
/// Adds an audit record to the current unit of work. It is saved together with the business change when
/// the unit of work saves, so a change and its audit record succeed or fail together.
/// <paramref name="userId"/> defaults to the signed-in user; pass it for actions taken before sign-in.
/// </summary>
public interface IAuditLogger
{
    Task LogAsync(string action, string entityType, string entityId, object? details = null,
        Guid? userId = null, CancellationToken ct = default);
}
