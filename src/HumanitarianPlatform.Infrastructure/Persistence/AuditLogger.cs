using System.Text.Json;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Infrastructure.Persistence;

/// <summary>
/// Adds the audit record to the shared DbContext without saving. The caller's unit of work saves it in the
/// same transaction as the business change, so the two cannot get out of step.
/// </summary>
public class AuditLogger : IAuditLogger
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IRequestContext _request;

    public AuditLogger(AppDbContext db, ICurrentUser currentUser, IRequestContext request)
    {
        _db = db;
        _currentUser = currentUser;
        _request = request;
    }

    public Task LogAsync(string action, string entityType, string entityId, object? details = null,
        Guid? userId = null, CancellationToken ct = default)
    {
        _db.AuditEvents.Add(new AuditEvent
        {
            UserId = userId ?? _currentUser.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details),
            IpAddress = _request.IpAddress,
            CorrelationId = _request.CorrelationId
        });
        return Task.CompletedTask;
    }
}
