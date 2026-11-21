using HumanitarianPlatform.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class AuditReader : IAuditReader
{
    private readonly AppDbContext _db;

    public AuditReader(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<AuditEventDto>> QueryAsync(string? entityType, string? entityId, int take,
        CancellationToken ct = default)
    {
        var query = _db.AuditEvents.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(e => e.EntityType == entityType);
        if (!string.IsNullOrWhiteSpace(entityId)) query = query.Where(e => e.EntityId == entityId);

        return await query
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.Id)
            .Take(Math.Clamp(take, 1, 200))
            .Select(e => new AuditEventDto(e.Id, e.OccurredAtUtc, e.UserId, e.Action, e.EntityType,
                e.EntityId, e.DetailsJson, e.IpAddress))
            .ToListAsync(ct);
    }
}
