using System.Net;
using System.Net.Mail;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Infrastructure.Notifications;

public record EmailSettings(string Host, int Port, string? User, string? Password, string From, bool EnableSsl);

/// <summary>The stored notification is the message the person reads in the app, so there is nothing to send.</summary>
public class InAppChannel : INotificationChannel
{
    public NotificationChannel Channel => NotificationChannel.InApp;

    public bool IsAvailable => true;

    public Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>Sends mail through any SMTP server. With no server configured it reports itself unavailable.</summary>
public class SmtpEmailChannel : INotificationChannel
{
    private readonly EmailSettings? _settings;

    public SmtpEmailChannel(EmailSettings? settings) => _settings = settings;

    public NotificationChannel Channel => NotificationChannel.Email;

    public bool IsAvailable => _settings is not null;

    public async Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default)
    {
        var settings = _settings ?? throw new InvalidOperationException("Email is not set up.");

        using var message = new MailMessage(settings.From, recipient, subject, body);
        using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.EnableSsl, Timeout = 10000 };
        if (!string.IsNullOrEmpty(settings.User)) client.Credentials = new NetworkCredential(settings.User, settings.Password);

        await client.SendMailAsync(message, ct);
    }
}

/// <summary>Factory pattern: hands out the channel for a notification's type.</summary>
public class NotificationChannelFactory : INotificationChannelFactory
{
    private readonly IReadOnlyList<INotificationChannel> _channels;

    public NotificationChannelFactory(IEnumerable<INotificationChannel> channels) => _channels = channels.ToList();

    public INotificationChannel Create(NotificationChannel channel)
        => _channels.FirstOrDefault(c => c.Channel == channel)
           ?? throw new InvalidOperationException($"No channel is registered for {channel}.");
}
