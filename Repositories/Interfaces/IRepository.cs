using System.Linq.Expressions;

namespace Ordella_deliverable2.Repositories.Interfaces;

/// <summary>
/// Deliverable 4 — Generic repository contract. One interface serves every entity
/// (Shop, Product, CustomerOrder, OrderItem) instead of writing CRUD code per entity.
/// </summary>
public interface IRepository<T> where T : class
{
    Task<IEnumerable<T>> GetAllAsync();
    Task<T?> GetByIdAsync(int id);
    Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate);
    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate);
    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate);
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null);

    /// <summary>Composable query for Include / OrderBy / paging.</summary>
    IQueryable<T> Query();

    Task AddAsync(T entity);
    void Update(T entity);
    void Remove(T entity);
    Task<int> SaveChangesAsync();
}
