using System.Linq.Expressions;

namespace HumanitarianPlatform.Application.Abstractions;

/// <summary>Repository pattern: the Application layer depends on this, never on EF Core directly.</summary>
public interface IRepository<T> where T : class
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
}

/// <summary>Unit of Work: one SaveChanges / one database transaction per business operation.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Runs <paramref name="work"/> and saves inside one transaction (safe with EF retry-on-failure).</summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default);
}
