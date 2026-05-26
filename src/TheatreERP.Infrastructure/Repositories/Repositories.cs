using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Interfaces;
using TheatreERP.Infrastructure.Data;

namespace TheatreERP.Infrastructure.Repositories;

/// <summary>
/// Generic repository implementation backed by EF Core.
/// Provides standard CRUD operations for any <see cref="BaseEntity"/> subtype.
/// </summary>
public class GenericRepository<TEntity> : IRepository<TEntity>
    where TEntity : BaseEntity
{
    protected readonly TheatreDbContext _context;
    protected readonly DbSet<TEntity>  _dbSet;

    public GenericRepository(TheatreDbContext context)
    {
        _context = context;
        _dbSet   = context.Set<TEntity>();
    }

    public virtual async Task<TEntity?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _dbSet.FindAsync(new object[] { id }, ct);

    public virtual async Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken ct = default)
        => await _dbSet.AsNoTracking().ToListAsync(ct);

    public virtual async Task<IReadOnlyList<TEntity>> FindAsync(
        Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default)
        => await _dbSet.AsNoTracking().Where(predicate).ToListAsync(ct);

    public virtual async Task<TEntity?> FindOneAsync(
        Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default)
        => await _dbSet.AsNoTracking().FirstOrDefaultAsync(predicate, ct);

    public virtual async Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default)
        => await _dbSet.AnyAsync(predicate, ct);

    public virtual async Task<int> CountAsync(
        Expression<Func<TEntity, bool>>? predicate = null, CancellationToken ct = default)
        => predicate is null
            ? await _dbSet.CountAsync(ct)
            : await _dbSet.CountAsync(predicate, ct);

    public virtual async Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default)
    {
        await _dbSet.AddAsync(entity, ct);
        return entity;
    }

    public virtual Task UpdateAsync(TEntity entity, CancellationToken ct = default)
    {
        _dbSet.Update(entity);
        return Task.CompletedTask;
    }

    public virtual async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _dbSet.FindAsync(new object[] { id }, ct);
        if (entity is null) return;

        entity.IsDeleted = true;
        entity.UpdatedAt = DateTime.UtcNow;
        _dbSet.Update(entity);
    }

    public virtual async Task HardDeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _dbSet.FindAsync(new object[] { id }, ct);
        if (entity is null) return;
        _dbSet.Remove(entity);
    }

    public virtual async Task<(IReadOnlyList<TEntity> Items, int TotalCount)> GetPagedAsync(
        int pageNumber,
        int pageSize,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken ct = default)
    {
        IQueryable<TEntity> query = _dbSet.AsNoTracking();

        if (predicate is not null)
            query = query.Where(predicate);

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}

/// <summary>
/// Rehearsal-specific repository with scheduling and eager-load queries.
/// </summary>
public sealed class RehearsalRepository : GenericRepository<Rehearsal>, IRehearsalRepository
{
    public RehearsalRepository(TheatreDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Rehearsal>> GetByDateRangeAsync(
        DateTime start, DateTime end, CancellationToken ct = default)
        => await _dbSet
            .AsNoTracking()
            .Include(r => r.Room)
            .Include(r => r.Repertoire)
            .Include(r => r.Conductor)
            .Where(r => r.StartTime >= start && r.EndTime <= end)
            .OrderBy(r => r.StartTime)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Rehearsal>> GetByConductorAsync(
        string conductorId, CancellationToken ct = default)
        => await _dbSet
            .AsNoTracking()
            .Include(r => r.Room)
            .Include(r => r.Repertoire)
            .Where(r => r.ConductorId == conductorId)
            .OrderBy(r => r.StartTime)
            .ToListAsync(ct);

    public async Task<bool> HasRoomConflictAsync(
        Guid roomId,
        DateTime start,
        DateTime end,
        Guid? excludeRehearsalId = null,
        CancellationToken ct = default)
    {
        var query = _dbSet.Where(r =>
            r.RoomId == roomId &&
            r.StartTime < end  &&
            r.EndTime   > start);

        if (excludeRehearsalId.HasValue)
            query = query.Where(r => r.Id != excludeRehearsalId.Value);

        return await query.AnyAsync(ct);
    }

    public async Task<Rehearsal?> GetWithParticipantsAsync(
        Guid rehearsalId, CancellationToken ct = default)
        => await _dbSet
            .Include(r => r.Room)
            .Include(r => r.Repertoire).ThenInclude(rp => rp.Roles)
            .Include(r => r.Conductor)
            .Include(r => r.Participants)
                .ThenInclude(p => p.User)
            .Include(r => r.Participants)
                .ThenInclude(p => p.RepertoireRole)
            .FirstOrDefaultAsync(r => r.Id == rehearsalId, ct);

    public async Task<IReadOnlyList<Rehearsal>> GetByParticipantAsync(
        string userId, CancellationToken ct = default)
        => await _dbSet
            .AsNoTracking()
            .Include(r => r.Room)
            .Include(r => r.Repertoire)
            .Include(r => r.Conductor)
            .Where(r => r.Participants.Any(p => p.UserId == userId))
            .OrderBy(r => r.StartTime)
            .ToListAsync(ct);
}

/// <summary>
/// Room-specific repository with availability lookup.
/// </summary>
public sealed class RoomRepository : GenericRepository<Room>, IRoomRepository
{
    public RoomRepository(TheatreDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Room>> GetAvailableRoomsAsync(
        DateTime start, DateTime end, CancellationToken ct = default)
    {
        // Return all active rooms that have no overlapping rehearsal in the window
        var bookedRoomIds = await _context.Set<Rehearsal>()
            .Where(r => r.StartTime < end && r.EndTime > start)
            .Select(r => r.RoomId)
            .Distinct()
            .ToListAsync(ct);

        return await _dbSet
            .AsNoTracking()
            .Where(r => r.IsActive && !bookedRoomIds.Contains(r.Id))
            .ToListAsync(ct);
    }
}

/// <summary>
/// Unit of Work implementation that coordinates all repositories under one
/// EF Core <see cref="TheatreDbContext"/> and one optional database transaction.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly TheatreDbContext _context;
    private IDbContextTransaction? _transaction;

    // Lazy-initialised repositories
    private IRehearsalRepository? _rehearsals;
    private IRoomRepository?      _rooms;
    private IRepository<Repertoire>?    _repertoires;
    private IRepository<RepertoireRole>? _repertoireRoles;

    public UnitOfWork(TheatreDbContext context) => _context = context;

    public IRehearsalRepository         Rehearsals       => _rehearsals      ??= new RehearsalRepository(_context);
    public IRoomRepository               Rooms            => _rooms           ??= new RoomRepository(_context);
    public IRepository<Repertoire>       Repertoires      => _repertoires     ??= new GenericRepository<Repertoire>(_context);
    public IRepository<RepertoireRole>   RepertoireRoles  => _repertoireRoles ??= new GenericRepository<RepertoireRole>(_context);

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);

    public async Task BeginTransactionAsync(CancellationToken ct = default)
        => _transaction = await _context.Database.BeginTransactionAsync(ct);

    public async Task CommitTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
            throw new InvalidOperationException("No active transaction to commit.");
        await _transaction.CommitAsync(ct);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public async Task RollbackTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction is null) return;
        await _transaction.RollbackAsync(ct);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _context.Dispose();
    }
}
