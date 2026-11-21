using System.Linq.Expressions;
using HumanitarianPlatform.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class EfRepository<T> : IRepository<T> where T : class
{
    protected readonly AppDbContext Db;

    public EfRepository(AppDbContext db) => Db = db;

    public async Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await Db.Set<T>().FindAsync(new object[] { id }, ct);

    public async Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
    {
        IQueryable<T> query = Db.Set<T>();
        if (filter is not null) query = query.Where(filter);
        return await query.ToListAsync(ct);
    }

    public async Task AddAsync(T entity, CancellationToken ct = default)
        => await Db.Set<T>().AddAsync(entity, ct);
}
