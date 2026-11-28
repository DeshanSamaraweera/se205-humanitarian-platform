using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class NotificationQueries : INotificationQueries
{
    private readonly AppDbContext _db;

    public NotificationQueries(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<NotificationDto>> ListInAppAsync(Guid userId, int take, CancellationToken ct = default)
    {
        var rows = await _db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.Channel == NotificationChannel.InApp)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(take)
            .ToListAsync(ct);

        return rows
            .Select(n => new NotificationDto(n.Id, RequestIdFrom(n.DedupKey), n.Subject, n.Body, n.Channel.ToString(),
                n.Status.ToString(), n.CreatedAtUtc))
            .ToList();
    }

    // The unique key is "event:requestId:channel".
    private static Guid? RequestIdFrom(string dedupKey)
    {
        var parts = dedupKey.Split(':');
        return parts.Length >= 3 && Guid.TryParse(parts[1], out var id) ? id : null;
    }
}
