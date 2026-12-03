using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Data;
using Ordella_deliverable2.Repositories.Interfaces;

namespace Ordella_deliverable2.Repositories;

/// <summary>
/// Deliverable 4 — Generic EF Core implementation of <see cref="IRepository{T}"/>.
/// Registered once as an open generic in Program.cs:
/// builder.Services.AddScoped(typeof(IRepository&lt;&gt;), typeof(Repository&lt;&gt;));
/// </summary>
public class Repository<T> : IRepository<T> where T : class
{
    protected readonly ApplicationDbContext Context;
    protected readonly DbSet<T> Set;

    public Repository(ApplicationDbContext context)
    {
        Context = context;
        Set = context.Set<T>();
    }

    public async Task<IEnumerable<T>> GetAllAsync() => await Set.ToListAsync();

    public async Task<T?> GetByIdAsync(int id) => await Set.FindAsync(id);

    public async Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        await Set.Where(predicate).ToListAsync();

    public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate) =>
        Set.FirstOrDefaultAsync(predicate);

    public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate) => Set.AnyAsync(predicate);

    public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null) =>
        predicate is null ? Set.CountAsync() : Set.CountAsync(predicate);

    public IQueryable<T> Query() => Set.AsQueryable();

    public async Task AddAsync(T entity) => await Set.AddAsync(entity);

    public void Update(T entity) => Set.Update(entity);

    public void Remove(T entity) => Set.Remove(entity);

    public Task<int> SaveChangesAsync() => Context.SaveChangesAsync();
}
