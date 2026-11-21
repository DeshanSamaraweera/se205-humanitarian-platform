using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Audit;

public class AuditService
{
    private readonly IAuditReader _reader;
    private readonly ICurrentUser _currentUser;

    public AuditService(IAuditReader reader, ICurrentUser currentUser)
    {
        _reader = reader;
        _currentUser = currentUser;
    }

    /// <summary>
    /// The controller already requires audit.read; it is checked again here because business logic
    /// must not rely on the API layer alone.
    /// </summary>
    public async Task<IReadOnlyList<AuditEventDto>> QueryAsync(string? entityType, string? entityId, int take,
        CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(Permissions.AuditRead))
            throw new UnauthorizedAccessException("You do not have permission to read the audit log.");

        return await _reader.QueryAsync(entityType, entityId, take, ct);
    }
}
