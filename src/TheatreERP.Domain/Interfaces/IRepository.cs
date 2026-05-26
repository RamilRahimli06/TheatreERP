using System.Linq.Expressions;
using TheatreERP.Domain.Entities;

namespace TheatreERP.Domain.Interfaces;

/// <summary>
/// Generic repository contract that every aggregate root repository implements.
/// Keeps infrastructure concerns out of the domain layer.
/// </summary>
/// <typeparam name="TEntity">Any class that inherits <see cref="BaseEntity"/>.</typeparam>
public interface IRepository<TEntity> where TEntity : BaseEntity
{
    /// <summary>Returns a single entity by its primary key, or <c>null</c> if not found.</summary>
    Task<TEntity?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Returns every non-deleted entity.</summary>
    Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Returns all entities that satisfy <paramref name="predicate"/>.</summary>
    Task<IReadOnlyList<TEntity>> FindAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default);

    /// <summary>Returns the first entity satisfying <paramref name="predicate"/>, or <c>null</c>.</summary>
    Task<TEntity?> FindOneAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default);

    /// <summary>Returns <c>true</c> if at least one entity satisfies <paramref name="predicate"/>.</summary>
    Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default);

    /// <summary>Counts entities, optionally filtered by <paramref name="predicate"/>.</summary>
    Task<int> CountAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken ct = default);

    /// <summary>Persists a new entity to the store.</summary>
    Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default);

    /// <summary>Marks an existing entity as modified.</summary>
    Task UpdateAsync(TEntity entity, CancellationToken ct = default);

    /// <summary>Sets <c>IsDeleted = true</c> without physically removing the row.</summary>
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Physically removes the row from the database.</summary>
    Task HardDeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Returns a paginated slice of entities.</summary>
    Task<(IReadOnlyList<TEntity> Items, int TotalCount)> GetPagedAsync(
        int pageNumber,
        int pageSize,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken ct = default);
}

/// <summary>
/// Rehearsal-specific repository with scheduling and participant queries.
/// </summary>
public interface IRehearsalRepository : IRepository<Rehearsal>
{
    /// <summary>Returns all rehearsals that overlap the given time window.</summary>
    Task<IReadOnlyList<Rehearsal>> GetByDateRangeAsync(
        DateTime start, DateTime end, CancellationToken ct = default);

    /// <summary>Returns every rehearsal where the user is the assigned conductor.</summary>
    Task<IReadOnlyList<Rehearsal>> GetByConductorAsync(
        string conductorId, CancellationToken ct = default);

    /// <summary>
    /// Checks whether a room is already booked in the given window,
    /// optionally excluding one rehearsal (used during updates).
    /// </summary>
    Task<bool> HasRoomConflictAsync(
        Guid roomId,
        DateTime start,
        DateTime end,
        Guid? excludeRehearsalId = null,
        CancellationToken ct = default);

    /// <summary>Returns a rehearsal with all navigation properties eagerly loaded.</summary>
    Task<Rehearsal?> GetWithParticipantsAsync(Guid rehearsalId, CancellationToken ct = default);

    /// <summary>Returns every rehearsal the user participates in as an artist.</summary>
    Task<IReadOnlyList<Rehearsal>> GetByParticipantAsync(
        string userId, CancellationToken ct = default);
}

/// <summary>
/// Room-specific repository with availability queries.
/// </summary>
public interface IRoomRepository : IRepository<Room>
{
    /// <summary>Returns rooms that have no booking overlapping the given window.</summary>
    Task<IReadOnlyList<Room>> GetAvailableRoomsAsync(
        DateTime start, DateTime end, CancellationToken ct = default);
}

/// <summary>
/// Unit of Work – coordinates all repositories under a single transaction.
/// Dispose to release the database connection.
/// </summary>
public interface IUnitOfWork : IDisposable
{
    IRehearsalRepository Rehearsals { get; }
    IRoomRepository Rooms { get; }
    IRepository<Repertoire> Repertoires { get; }
    IRepository<RepertoireRole> RepertoireRoles { get; }

    /// <summary>Flushes all pending changes to the database.</summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Begins an explicit database transaction.</summary>
    Task BeginTransactionAsync(CancellationToken ct = default);

    /// <summary>Commits the current transaction.</summary>
    Task CommitTransactionAsync(CancellationToken ct = default);

    /// <summary>Rolls back the current transaction.</summary>
    Task RollbackTransactionAsync(CancellationToken ct = default);
}
