using HumanitarianPlatform.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _db;

    public UnitOfWork(AppDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default)
    {
        // Required when EnableRetryOnFailure is on: the whole transaction is retried as one unit.
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await work(ct);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }
}
