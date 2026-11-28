using System.Text.Json;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Notifications;

/// <summary>
/// Tells the person who asked for help what happened: an in-app message, and an email when a mail server is set up.
/// Runs from the outbox, which delivers at least once, so it is built to be repeated safely:
/// every message has a unique key (event, request, channel), a message that was sent is never sent again,
/// and one that failed is tried again on the next attempt.
/// </summary>
public class NotificationHandler : IOutboxMessageHandler
{
    private static readonly NotificationChannel[] Channels = { NotificationChannel.InApp, NotificationChannel.Email };

    private readonly IRepository<AssistanceRequest> _requests;
    private readonly IRepository<User> _users;
    private readonly IRepository<Notification> _notifications;
    private readonly INotificationChannelFactory _channels;
    private readonly IUnitOfWork _uow;

    public NotificationHandler(IRepository<AssistanceRequest> requests, IRepository<User> users,
        IRepository<Notification> notifications, INotificationChannelFactory channels, IUnitOfWork uow)
    {
        _requests = requests;
        _users = users;
        _notifications = notifications;
        _channels = channels;
        _uow = uow;
    }

    public string MessageType => OutboxTypes.RequestNotification;

    public async Task HandleAsync(string payloadJson, CancellationToken ct = default)
    {
        using var document = JsonDocument.Parse(payloadJson);
        var requestId = document.RootElement.GetProperty("requestId").GetGuid();
        var eventName = document.RootElement.GetProperty("event").GetString()
            ?? throw new InvalidOperationException("The message names no event.");

        var request = await _requests.GetByIdAsync(requestId, ct);
        if (request is null) return;
        var user = await _users.GetByIdAsync(request.RequesterUserId, ct);
        if (user is null) return;

        var (subject, body) = NotificationTemplates.Build(eventName, request);
        var failures = new List<string>();

        foreach (var channel in Channels)
        {
            var dedupKey = $"{eventName}:{requestId}:{channel}";
            var notification = (await _notifications.ListAsync(n => n.DedupKey == dedupKey, ct)).FirstOrDefault();

            if (notification is null)
            {
                var recipient = channel == NotificationChannel.Email ? user.Email : user.Id.ToString();
                notification = new Notification(user.Id, recipient, channel, eventName, user.PreferredLanguage,
                    subject, body, dedupKey);
                await _notifications.AddAsync(notification, ct);
            }
            else if (notification.Status is NotificationStatus.Sent or NotificationStatus.Skipped)
            {
                continue; // already dealt with: handling the same event again must not notify again
            }

            var sender = _channels.Create(channel);
            if (!sender.IsAvailable)
            {
                notification.MarkSkipped($"The {channel} channel is not set up.");
                continue;
            }

            try
            {
                await sender.SendAsync(notification.Recipient, subject, body, ct);
                notification.MarkSent();
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                notification.MarkFailed(ex.Message);
                failures.Add($"{channel}: {ex.Message}");
            }
        }

        // Save what happened (sent, skipped, failed) first, then fail loudly so the outbox tries again later.
        await _uow.SaveChangesAsync(ct);
        if (failures.Count > 0)
            throw new InvalidOperationException("Some messages could not be sent and will be retried. " + string.Join("; ", failures));
    }
}
