using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Audit;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Audit;

public class AuditServiceTests
{
    private sealed class FakeAuditReader : IAuditReader
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<AuditEventDto>> QueryAsync(string? entityType, string? entityId, int take,
            CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<AuditEventDto>>(Array.Empty<AuditEventDto>());
        }
    }

    [Fact]
    public async Task Reading_the_audit_log_needs_audit_read_even_when_the_service_is_called_directly()
    {
        var reader = new FakeAuditReader();
        var service = new AuditService(reader, new FakeCurrentUser(Permissions.ReportsView));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.QueryAsync(null, null, 10));

        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task A_user_with_audit_read_can_query_the_log()
    {
        var reader = new FakeAuditReader();
        var service = new AuditService(reader, new FakeCurrentUser(Permissions.AuditRead));

        await service.QueryAsync(null, null, 10);

        Assert.Equal(1, reader.Calls);
    }
}
