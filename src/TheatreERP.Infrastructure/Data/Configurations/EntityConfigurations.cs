using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TheatreERP.Domain.Entities;

namespace TheatreERP.Infrastructure.Data.Configurations;

/// <summary>Fluent API configuration for <see cref="AppUser"/>.</summary>
public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.Property(u => u.FirstName)
            .IsRequired()
            .HasMaxLength(100);

        b.Property(u => u.LastName)
            .IsRequired()
            .HasMaxLength(100);

        b.Property(u => u.Role)
            .HasConversion<int>()
            .IsRequired();

        b.Property(u => u.Specialisation)
            .HasMaxLength(200);

        b.Property(u => u.RefreshToken)
            .HasMaxLength(500);

        b.Property(u => u.IsActive)
            .HasDefaultValue(true);

        b.Property(u => u.IsDeleted)
            .HasDefaultValue(false);

        b.HasIndex(u => u.Email)
            .IsUnique()
            .HasDatabaseName("UX_Users_Email");

        b.HasMany(u => u.ConductedRehearsals)
            .WithOne(r => r.Conductor)
            .HasForeignKey(r => r.ConductorId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasMany(u => u.RehearsalParticipations)
            .WithOne(p => p.User)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Fluent API configuration for <see cref="Room"/>.</summary>
public sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> b)
    {
        b.ToTable("Rooms");
        b.HasKey(r => r.Id);

        b.Property(r => r.Name)
            .IsRequired()
            .HasMaxLength(200);

        b.Property(r => r.Location)
            .HasMaxLength(300);

        b.Property(r => r.Capacity)
            .IsRequired();

        b.Property(r => r.Equipment)
            .HasColumnType("nvarchar(max)");

        b.Property(r => r.IsActive)
            .HasDefaultValue(true);

        b.Property(r => r.Notes)
            .HasMaxLength(2000);

        b.Property(r => r.IsDeleted)
            .HasDefaultValue(false);

        b.HasIndex(r => r.Name)
            .HasDatabaseName("IX_Rooms_Name");

        b.HasIndex(r => r.IsDeleted)
            .HasDatabaseName("IX_Rooms_IsDeleted");
    }
}

/// <summary>Fluent API configuration for <see cref="Repertoire"/>.</summary>
public sealed class RepertoireConfiguration : IEntityTypeConfiguration<Repertoire>
{
    public void Configure(EntityTypeBuilder<Repertoire> b)
    {
        b.ToTable("Repertoires");
        b.HasKey(r => r.Id);

        b.Property(r => r.Title)
            .IsRequired()
            .HasMaxLength(300);

        b.Property(r => r.Composer)
            .HasMaxLength(200);

        b.Property(r => r.Genre)
            .IsRequired()
            .HasMaxLength(100);

        b.Property(r => r.ActCount)
            .IsRequired();

        b.Property(r => r.ApproximateDurationMinutes)
            .IsRequired();

        b.Property(r => r.Librettist)
            .HasMaxLength(200);

        b.Property(r => r.IsActive)
            .HasDefaultValue(true);

        b.Property(r => r.Notes)
            .HasMaxLength(4000);

        b.Property(r => r.IsDeleted)
            .HasDefaultValue(false);

        b.HasMany(r => r.Roles)
            .WithOne(rr => rr.Repertoire)
            .HasForeignKey(rr => rr.RepertoireId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasMany(r => r.Rehearsals)
            .WithOne(rh => rh.Repertoire)
            .HasForeignKey(rh => rh.RepertoireId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(r => new { r.Title, r.IsDeleted })
            .HasDatabaseName("IX_Repertoires_Title_IsDeleted");
    }
}

/// <summary>Fluent API configuration for <see cref="RepertoireRole"/>.</summary>
public sealed class RepertoireRoleConfiguration : IEntityTypeConfiguration<RepertoireRole>
{
    public void Configure(EntityTypeBuilder<RepertoireRole> b)
    {
        b.ToTable("RepertoireRoles");
        b.HasKey(r => r.Id);

        b.Property(r => r.RoleName)
            .IsRequired()
            .HasMaxLength(200);

        b.Property(r => r.RoleType)
            .IsRequired()
            .HasMaxLength(100);

        b.Property(r => r.ImportanceTier)
            .IsRequired()
            .HasMaxLength(50);

        b.Property(r => r.Notes)
            .HasMaxLength(1000);

        b.Property(r => r.IsDeleted)
            .HasDefaultValue(false);

        b.HasMany(r => r.Participants)
            .WithOne(p => p.RepertoireRole)
            .HasForeignKey(p => p.RepertoireRoleId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

/// <summary>Fluent API configuration for <see cref="Rehearsal"/>.</summary>
public sealed class RehearsalConfiguration : IEntityTypeConfiguration<Rehearsal>
{
    public void Configure(EntityTypeBuilder<Rehearsal> b)
    {
        b.ToTable("Rehearsals");
        b.HasKey(r => r.Id);

        b.Property(r => r.Title)
            .IsRequired()
            .HasMaxLength(200);

        b.Property(r => r.StartTime)
            .IsRequired();

        b.Property(r => r.EndTime)
            .IsRequired();

        b.Property(r => r.Status)
            .IsRequired()
            .HasConversion<int>();

        b.Property(r => r.RehearsalType)
            .IsRequired()
            .HasMaxLength(100);

        b.Property(r => r.Notes)
            .HasMaxLength(4000);

        b.Property(r => r.CancellationReason)
            .HasMaxLength(1000);

        b.Property(r => r.IsDeleted)
            .HasDefaultValue(false);

        b.HasOne(r => r.Room)
            .WithMany(rm => rm.Rehearsals)
            .HasForeignKey(r => r.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(r => r.Repertoire)
            .WithMany(rp => rp.Rehearsals)
            .HasForeignKey(r => r.RepertoireId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(r => r.Conductor)
            .WithMany(u => u.ConductedRehearsals)
            .HasForeignKey(r => r.ConductorId)
            .OnDelete(DeleteBehavior.Restrict);

        // Performance-critical composite index for conflict detection
        b.HasIndex(r => new { r.RoomId, r.StartTime, r.EndTime })
            .HasDatabaseName("IX_Rehearsals_Room_TimeSlot");

        b.HasIndex(r => r.ConductorId)
            .HasDatabaseName("IX_Rehearsals_ConductorId");

        b.HasIndex(r => r.StartTime)
            .HasDatabaseName("IX_Rehearsals_StartTime");

        b.HasIndex(r => r.Status)
            .HasDatabaseName("IX_Rehearsals_Status");

        b.HasIndex(r => r.IsDeleted)
            .HasDatabaseName("IX_Rehearsals_IsDeleted");
    }
}

/// <summary>Fluent API configuration for <see cref="RehearsalParticipant"/>.</summary>
public sealed class RehearsalParticipantConfiguration : IEntityTypeConfiguration<RehearsalParticipant>
{
    public void Configure(EntityTypeBuilder<RehearsalParticipant> b)
    {
        b.ToTable("RehearsalParticipants");

        // Composite primary key
        b.HasKey(p => new { p.RehearsalId, p.UserId });

        b.Property(p => p.Notes)
            .HasMaxLength(1000);

        b.Property(p => p.AddedAt)
            .IsRequired();

        b.HasOne(p => p.Rehearsal)
            .WithMany(r => r.Participants)
            .HasForeignKey(p => p.RehearsalId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(p => p.User)
            .WithMany(u => u.RehearsalParticipations)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(p => p.RepertoireRole)
            .WithMany(r => r.Participants)
            .HasForeignKey(p => p.RepertoireRoleId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(p => p.UserId)
            .HasDatabaseName("IX_RehearsalParticipants_UserId");
    }
}

public sealed class AppUserIsFirstLoginConfiguration
    : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.Property(u => u.IsFirstLogin)
            .HasDefaultValue(true)
            .HasColumnName("IsFirstLogin");
    }
}
