using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HumanitarianPlatform.Infrastructure.Outbox;

/// <summary>
/// Background worker for the transactional outbox. Every two seconds it picks up messages that are due,
/// hands each to its handler, and retries failures with exponential backoff (up to 10 attempts).
/// Delivery is at least once, so handlers are idempotent.
/// </summary>
public class OutboxProcessor : BackgroundService
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<OutboxProcessor> _logger;

    public OutboxProcessor(IServiceScopeFactory scopes, ILogger<OutboxProcessor> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessDueMessagesAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Reading the outbox failed; trying again shortly.");
            }

            try
            {
                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // shutting down
            }
        }
    }

    private async Task ProcessDueMessagesAsync(CancellationToken ct)
    {
        List<Guid> ids;
        using (var scope = _scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;
            ids = await db.OutboxMessages
                .Where(m => m.ProcessedAtUtc == null && m.NextAttemptAtUtc <= now && m.Attempts < MaxAttempts)
                .OrderBy(m => m.CreatedAtUtc)
                .Select(m => m.Id)
                .Take(20)
                .ToListAsync(ct);
        }

        foreach (var id in ids) await ProcessOneAsync(id, ct);
    }

    // One scope per message, so a failing message cannot leave half-applied changes behind for the next one.
    private async Task ProcessOneAsync(Guid id, CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var message = await db.OutboxMessages.FindAsync(new object[] { id }, ct);
            if (message is null || message.ProcessedAtUtc is not null) return;

            var handler = scope.ServiceProvider.GetServices<IOutboxMessageHandler>()
                .FirstOrDefault(h => h.MessageType == message.Type)
                ?? throw new InvalidOperationException($"No handler is registered for outbox message type '{message.Type}'.");

            // Delivery is at least once: if the app stops between the handler finishing and this save, the message
            // is handled again, which is safe because handlers are idempotent. If the handler throws, the message
            // stays unprocessed and is retried with backoff.
            await handler.HandleAsync(message.PayloadJson, ct);
            message.MarkProcessed();
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Outbox message {MessageId} failed and will be retried.", id);
            await RecordFailureAsync(id, ex, ct);
        }
    }

    private async Task RecordFailureAsync(Guid id, Exception error, CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = await db.OutboxMessages.FindAsync(new object[] { id }, ct);
        if (message is null) return;

        var text = error.Message.Length > 500 ? error.Message[..500] : error.Message;
        message.MarkFailed(text);
        await db.SaveChangesAsync(ct);
    }
}
