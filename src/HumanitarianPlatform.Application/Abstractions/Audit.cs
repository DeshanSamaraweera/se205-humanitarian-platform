namespace HumanitarianPlatform.Application.Abstractions;

public record AuditEventDto(long Id, DateTime OccurredAtUtc, Guid? UserId, string Action,
    string EntityType, string EntityId, string? DetailsJson, string? IpAddress);

public interface IAuditReader
{
    Task<IReadOnlyList<AuditEventDto>> QueryAsync(string? entityType, string? entityId, int take,
        CancellationToken ct = default);
}
