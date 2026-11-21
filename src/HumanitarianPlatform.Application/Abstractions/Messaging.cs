using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Abstractions;

// ---------- Domain events (Observer / Pub-Sub via the transactional outbox) ----------

public interface IDomainEvent { }

public record RequestSubmitted(Guid RequestId) : IDomainEvent;
public record RecommendationDecided(Guid RecommendationId, Guid RequestId, DecisionAction Action) : IDomainEvent;
public record RequestAssigned(Guid RequestId, Guid RequesterUserId) : IDomainEvent;

/// <summary>Handlers must be idempotent: the outbox guarantees at-least-once delivery.</summary>
public interface IEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent @event, CancellationToken ct = default);
}

// ---------- Notification channels (Factory pattern) ----------

public interface INotificationChannel
{
    NotificationChannel Channel { get; }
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
