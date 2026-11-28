using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

public class Notification : Entity
{
    protected Notification() { }

    public Notification(Guid? userId, string recipient, NotificationChannel channel, string templateKey,
        string language, string subject, string body, string dedupKey)
    {
        if (string.IsNullOrWhiteSpace(dedupKey))
            throw new DomainException("A dedup key is required.");

        UserId = userId;
        Recipient = recipient;
        Channel = channel;
        TemplateKey = templateKey;
        Language = language;
        Subject = subject;
        Body = body;
        DedupKey = dedupKey;
    }

    public Guid? UserId { get; private set; }
    public string Recipient { get; private set; } = "";
    public NotificationChannel Channel { get; private set; }
    public string TemplateKey { get; private set; } = "";
    public string Language { get; private set; } = "en";
    public string Subject { get; private set; } = "";
    public string Body { get; private set; } = "";
    /// <summary>
    /// Unique per logical notification, e.g. "request-assigned:{requestId}:email".
    /// A unique index on this column means processing the same event twice cannot notify twice.
    /// </summary>
    public string DedupKey { get; private set; } = "";
    public NotificationStatus Status { get; private set; } = NotificationStatus.Pending;
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }
    public DateTime? SentAtUtc { get; private set; }

    public void MarkSent()
    {
        Status = NotificationStatus.Sent;
        Attempts++;
        LastError = null;
        SentAtUtc = DateTime.UtcNow;
    }

    public void MarkSkipped(string reason)
    {
        Status = NotificationStatus.Skipped;
        LastError = reason;
    }

    public void MarkFailed(string error)
    {
        Status = NotificationStatus.Failed;
        Attempts++;
        LastError = error;
    }
}

/// <summary>
/// Transactional outbox: written in the same transaction as the business change, processed later by a
/// background worker. This is what makes the workflow asynchronous and safe to retry.
/// </summary>
public class OutboxMessage : Entity
{
    protected OutboxMessage() { }

    public OutboxMessage(string type, string payloadJson)
    {
        Type = type;
        PayloadJson = payloadJson;
    }

    public string Type { get; private set; } = "";
    public string PayloadJson { get; private set; } = "{}";
    public DateTime? ProcessedAtUtc { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }
    public DateTime NextAttemptAtUtc { get; private set; } = DateTime.UtcNow;

    public void MarkProcessed()
    {
        ProcessedAtUtc = DateTime.UtcNow;
        LastError = null;
    }

    /// <summary>Exponential backoff, capped at 5 minutes.</summary>
    public void MarkFailed(string error)
    {
        Attempts++;
        LastError = error;
        NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(Math.Min(300, 5 * Math.Pow(2, Attempts)));
    }
}
