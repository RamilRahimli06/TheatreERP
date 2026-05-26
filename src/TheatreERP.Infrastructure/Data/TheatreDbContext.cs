using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TheatreERP.Domain.Entities;

namespace TheatreERP.Infrastructure.Data;

/// <summary>
/// Primary EF Core database context for the Theatre ERP system.
/// Inherits from <see cref="IdentityDbContext{TUser}"/> to merge
/// ASP.NET Core Identity tables into the same schema.
/// All entity configuration is applied via separate
/// <see cref="IEntityTypeConfiguration{T}"/> classes discovered automatically.
/// </summary>
public sealed class TheatreDbContext : IdentityDbContext<AppUser>
{
    public TheatreDbContext(DbContextOptions<TheatreDbContext> options) : base(options) { }

    // ---- Domain DbSets ----

    public DbSet<Room>                 Rooms                 => Set<Room>();
    public DbSet<Repertoire>           Repertoires           => Set<Repertoire>();
    public DbSet<RepertoireRole>       RepertoireRoles       => Set<RepertoireRole>();
    public DbSet<Rehearsal>            Rehearsals            => Set<Rehearsal>();
    public DbSet<RehearsalParticipant> RehearsalParticipants => Set<RehearsalParticipant>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Auto-discover all IEntityTypeConfiguration<T> in this assembly
        builder.ApplyConfigurationsFromAssembly(typeof(TheatreDbContext).Assembly);

        // Rename ASP.NET Core Identity tables to match domain naming conventions
        builder.Entity<AppUser>()
            .ToTable("Users");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRole>()
            .ToTable("Roles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>()
            .ToTable("UserRoles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<string>>()
            .ToTable("UserClaims");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>()
            .ToTable("UserLogins");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>>()
            .ToTable("RoleClaims");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<string>>()
            .ToTable("UserTokens");

        // Global soft-delete query filters
        builder.Entity<Room>()         .HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Repertoire>()   .HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<RepertoireRole>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Rehearsal>()    .HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<AppUser>()      .HasQueryFilter(e => !e.IsDeleted);
    }

    /// <summary>
    /// Intercepts every save to auto-stamp audit fields on
    /// <see cref="BaseEntity"/> derivatives before writing to the database.
    /// </summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var entries = ChangeTracker.Entries<BaseEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified);

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedAt = DateTime.UtcNow;

            entry.Entity.UpdatedAt = DateTime.UtcNow;
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
