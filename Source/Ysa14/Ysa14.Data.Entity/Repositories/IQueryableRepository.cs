using System.Linq.Expressions;

namespace Ysa14.Data.Entity.Repositories;

/// <summary>
/// Repository interface for queryable read operations with advanced filtering.
/// </summary>
/// <typeparam name="TEntity">The entity type</typeparam>
public interface IQueryableRepository<TEntity> : IRepository<TEntity> where TEntity : class
{
    /// <summary>
    /// Gets a queryable for the entity type.
    /// </summary>
    IQueryable<TEntity> Query(bool asNoTracking = true);

    /// <summary>
    /// Gets entities with pagination.
    /// </summary>
    Task<(IReadOnlyList<TEntity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets entities with include expressions for eager loading.
    /// </summary>
    Task<IReadOnlyList<TEntity>> GetWithIncludesAsync(
        Expression<Func<TEntity, bool>>? predicate,
        CancellationToken cancellationToken = default,
        params Expression<Func<TEntity, object>>[] includes);
}
