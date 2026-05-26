using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Enums;
using TheatreERP.Infrastructure.Data;

namespace TheatreERP.Infrastructure.Data.Seed;

/// <summary>
/// Bootstraps reference data that every new environment needs to be operational.
///
/// <para>Design principles:</para>
/// <list type="bullet">
///   <item>Idempotent – running multiple times produces the same result as running once.</item>
///   <item>Identity users are created via <see cref="UserManager{TUser}"/> so passwords
///         are hashed with the correct PBKDF2 algorithm that ASP.NET Core Identity uses.</item>
///   <item>All other entities are seeded directly through <see cref="TheatreDbContext"/>
///         using deterministic <see cref="Guid"/> values so foreign-key relationships are
///         stable across wipes and restores.</item>
///   <item>Every seed block checks for existence before inserting to avoid
///         duplicate-key violations on subsequent runs.</item>
/// </list>
/// </summary>
public static class DatabaseSeeder
{
    // ═════════════════════════════════════════════════════════════════════════
    // STABLE SEED GUIDs
    // All primary keys are hard-coded so cross-table relationships never break.
    // ═════════════════════════════════════════════════════════════════════════

    // ── Users ─────────────────────────────────────────────────────────────────
    public static class UserIds
    {
        public const string Admin     = "a1b2c3d4-0001-0000-0000-000000000001";
        public const string Conductor = "a1b2c3d4-0001-0000-0000-000000000002";
        public const string Vocalist  = "a1b2c3d4-0001-0000-0000-000000000003";
    }

    // ── Rooms ─────────────────────────────────────────────────────────────────
    public static class RoomIds
    {
        public static readonly Guid Room1      = new("b1c2d3e4-0002-0000-0000-000000000001");
        public static readonly Guid Room2      = new("b1c2d3e4-0002-0000-0000-000000000002");
        public static readonly Guid OperaStudio = new("b1c2d3e4-0002-0000-0000-000000000003");
        public static readonly Guid MainStage  = new("b1c2d3e4-0002-0000-0000-000000000004");
    }

    // ── Repertoires ───────────────────────────────────────────────────────────
    public static class RepertoireIds
    {
        public static readonly Guid Koroglu = new("c1d2e3f4-0003-0000-0000-000000000001");
        public static readonly Guid Otello  = new("c1d2e3f4-0003-0000-0000-000000000002");
    }

    // ── Repertoire Roles ──────────────────────────────────────────────────────
    public static class RoleIds
    {
        // Koroglu roles
        public static readonly Guid Nigar    = new("d1e2f3a4-0004-0000-0000-000000000001");
        public static readonly Guid HasanXan = new("d1e2f3a4-0004-0000-0000-000000000002");

        // Otello roles
        public static readonly Guid OtelloRole   = new("d1e2f3a4-0004-0000-0000-000000000003");
        public static readonly Guid Desdemona     = new("d1e2f3a4-0004-0000-0000-000000000004");
    }

    // ═════════════════════════════════════════════════════════════════════════
    // ENTRY POINT
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Runs the full seed pipeline: roles → users → rooms → repertoires → repertoire roles.
    /// Each step is idempotent and guarded by an existence check.
    /// </summary>
    /// <param name="serviceProvider">
    /// The root <see cref="IServiceProvider"/> from which a new scope is created.
    /// This keeps the seeder's DbContext/UserManager lifetime independent of any
    /// request pipeline.
    /// </param>
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        var logger      = sp.GetRequiredService<ILogger<TheatreDbContext>>();
        var db          = sp.GetRequiredService<TheatreDbContext>();
        var userManager = sp.GetRequiredService<UserManager<AppUser>>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();

        try
        {
            // Drop __EFMigrationsHistory if present from a previous MigrateAsync call.
            // It is a regular user table that fools EnsureCreatedAsync into thinking
            // the database is already fully initialised, causing it to skip schema
            // creation even though no application tables exist yet.
            // This table is unused because we use EnsureCreatedAsync instead of
            // MigrateAsync, so removing it is safe.
            await db.Database.ExecuteSqlRawAsync(
                "DROP TABLE IF EXISTS \"__EFMigrationsHistory\"");

            // Create the full schema from the current EF model if it doesn't already
            // exist. This is idempotent: if the application tables are already present
            // it returns false and makes no changes.
            await db.Database.EnsureCreatedAsync();

            logger.LogInformation("DatabaseSeeder: starting seed pipeline.");

            await SeedIdentityRolesAsync(roleManager, logger);
            await SeedUsersAsync(userManager, logger);
            await SeedRoomsAsync(db, logger);
            await SeedRepertoiresAsync(db, logger);
            await SeedRepertoireRolesAsync(db, logger);

            logger.LogInformation("DatabaseSeeder: seed pipeline completed successfully.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "DatabaseSeeder: seed pipeline encountered an unrecoverable error.");
            throw;
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // STEP 1 – IDENTITY ROLES
    // ═════════════════════════════════════════════════════════════════════════

    private static async Task SeedIdentityRolesAsync(
        RoleManager<IdentityRole> roleManager,
        ILogger                   logger)
    {
        // Create one Identity role for each value in the UserRole enum.
        foreach (var roleName in Enum.GetNames<UserRole>())
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));

                if (result.Succeeded)
                    logger.LogInformation("DatabaseSeeder: Identity role '{Role}' created.", roleName);
                else
                    logger.LogWarning(
                        "DatabaseSeeder: failed to create role '{Role}'. Errors: {Errors}",
                        roleName,
                        string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // STEP 2 – USERS (passwords hashed by UserManager/PBKDF2)
    // ═════════════════════════════════════════════════════════════════════════

    private static async Task SeedUsersAsync(
        UserManager<AppUser> userManager,
        ILogger              logger)
    {
        // ── Administrator ──────────────────────────────────────────────────────
        await EnsureUserAsync(
            userManager: userManager,
            logger:      logger,
            id:          UserIds.Admin,
            firstName:   "Rashad",
            lastName:    "Mammadov",
            email:       "admin@theatre-erp.com",
            password:    "Admin@Theatre2025!",
            role:        UserRole.Administrator,
            specialisation: "System Administrator",
            securityStamp: "ADMIN-SECURITY-STAMP-001");

        // ── Conductor ──────────────────────────────────────────────────────────
        await EnsureUserAsync(
            userManager: userManager,
            logger:      logger,
            id:          UserIds.Conductor,
            firstName:   "Fikret",
            lastName:    "Əmirov",
            email:       "conductor@theatre-erp.com",
            password:    "Conductor@Theatre2025!",
            role:        UserRole.Conductor,
            specialisation: "Principal Conductor",
            securityStamp: "CONDUCTOR-SECURITY-STAMP-002");

        // ── Vocalist (Artist) ──────────────────────────────────────────────────
        await EnsureUserAsync(
            userManager: userManager,
            logger:      logger,
            id:          UserIds.Vocalist,
            firstName:   "Fidan",
            lastName:    "Qasimova",
            email:       "vocalist@theatre-erp.com",
            password:    "Vocalist@Theatre2025!",
            role:        UserRole.Artist,
            specialisation: "Soprano",
            securityStamp: "VOCALIST-SECURITY-STAMP-003");
    }

    /// <summary>
    /// Creates a user with a properly hashed password only if no user with
    /// the same email already exists in the store.
    /// </summary>
    private static async Task EnsureUserAsync(
        UserManager<AppUser> userManager,
        ILogger              logger,
        string               id,
        string               firstName,
        string               lastName,
        string               email,
        string               password,
        UserRole             role,
        string               specialisation,
        string               securityStamp)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            logger.LogDebug("DatabaseSeeder: user '{Email}' already exists. Skipping.", email);
            return;
        }

        var user = new AppUser
        {
            Id             = id,
            FirstName      = firstName,
            LastName       = lastName,
            Email          = email,
            NormalizedEmail = email.ToUpperInvariant(),
            UserName       = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Role           = role,
            Specialisation = specialisation,
            IsActive       = true,
            IsDeleted      = false,
            CreatedAt      = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            // Security stamp must be set before CreateAsync is called.
            SecurityStamp  = securityStamp,
            EmailConfirmed = true
        };

        // UserManager.CreateAsync hashes the password with PBKDF2 (Identity default).
        var createResult = await userManager.CreateAsync(user, password);

        if (!createResult.Succeeded)
        {
            var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
            logger.LogError(
                "DatabaseSeeder: failed to create user '{Email}'. Errors: {Errors}",
                email, errors);
            return;
        }

        // Assign the matching ASP.NET Core Identity role for policy evaluation.
        var roleResult = await userManager.AddToRoleAsync(user, role.ToString());

        if (!roleResult.Succeeded)
        {
            logger.LogWarning(
                "DatabaseSeeder: user '{Email}' created but role '{Role}' assignment failed. " +
                "Errors: {Errors}",
                email, role.ToString(),
                string.Join(", ", roleResult.Errors.Select(e => e.Description)));
        }
        else
        {
            logger.LogInformation(
                "DatabaseSeeder: user '{Email}' created with role '{Role}'.",
                email, role.ToString());
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // STEP 3 – ROOMS
    // ═════════════════════════════════════════════════════════════════════════

    private static async Task SeedRoomsAsync(TheatreDbContext db, ILogger logger)
    {
        // Build the list of rooms we want to ensure exist.
        var rooms = new List<Room>
        {
            new()
            {
                Id        = RoomIds.Room1,
                Name      = "Room 1",
                Location  = "Floor 1 – West Wing",
                Capacity  = 30,
                Equipment = "[\"Piano\",\"Mirror Wall\",\"Sound System\"]",
                IsActive  = true,
                IsDeleted = false,
                CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes     = "General-purpose rehearsal room suitable for small ensemble work."
            },
            new()
            {
                Id        = RoomIds.Room2,
                Name      = "Room 2",
                Location  = "Floor 1 – East Wing",
                Capacity  = 25,
                Equipment = "[\"Piano\",\"Barre Rails\",\"Sprung Floor\"]",
                IsActive  = true,
                IsDeleted = false,
                CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes     = "Used primarily for ballet and movement rehearsals."
            },
            new()
            {
                Id        = RoomIds.OperaStudio,
                Name      = "Opera Studio",
                Location  = "Floor 2 – North Wing",
                Capacity  = 60,
                Equipment = "[\"Concert Grand Piano\",\"Full PA System\",\"Stage Lighting\",\"Projection Screen\"]",
                IsActive  = true,
                IsDeleted = false,
                CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes     = "Full staging rehearsals. Equipped with professional PA and theatrical lighting."
            },
            new()
            {
                Id        = RoomIds.MainStage,
                Name      = "Main Stage",
                Location  = "Ground Floor – Centre",
                Capacity  = 500,
                Equipment = "[\"Orchestra Pit\",\"Fly System\",\"Full Stage Lighting Rig\",\"PA System\",\"Revolve\"]",
                IsActive  = true,
                IsDeleted = false,
                CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes     = "Full-scale production stage. Reserved for dress rehearsals and performances."
            }
        };

        // Fetch existing room IDs in one round-trip.
        var existingIds = await db.Rooms
            .IgnoreQueryFilters()
            .Select(r => r.Id)
            .ToHashSetAsync();

        var toAdd = rooms.Where(r => !existingIds.Contains(r.Id)).ToList();

        if (toAdd.Count == 0)
        {
            logger.LogDebug("DatabaseSeeder: all rooms already exist. Skipping room seed.");
            return;
        }

        await db.Rooms.AddRangeAsync(toAdd);
        await db.SaveChangesAsync();

        logger.LogInformation(
            "DatabaseSeeder: {Count} room(s) seeded: {Names}.",
            toAdd.Count,
            string.Join(", ", toAdd.Select(r => r.Name)));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // STEP 4 – REPERTOIRES
    // ═════════════════════════════════════════════════════════════════════════

    private static async Task SeedRepertoiresAsync(TheatreDbContext db, ILogger logger)
    {
        var repertoires = new List<Repertoire>
        {
            new()
            {
                Id                        = RepertoireIds.Koroglu,
                Title                     = "Koroğlu",
                Composer                  = "Üzeyir Hacıbəyov",
                Genre                     = "Opera",
                ActCount                  = 5,
                ApproximateDurationMinutes = 165,
                Librettist                = "Hüseyn Cavid, Samad Vurgun",
                PremiereDate              = new DateOnly(1937, 4, 30),
                IsActive                  = true,
                IsDeleted                 = false,
                CreatedAt                 = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes                     = "A landmark of Azerbaijani opera. Based on the national epic of Koroğlu. " +
                                            "World premiere at the Azerbaijan State Academic Opera and Ballet Theatre, Baku."
            },
            new()
            {
                Id                        = RepertoireIds.Otello,
                Title                     = "Otello",
                Composer                  = "Giuseppe Verdi",
                Genre                     = "Opera",
                ActCount                  = 4,
                ApproximateDurationMinutes = 150,
                Librettist                = "Arrigo Boito",
                PremiereDate              = new DateOnly(1887, 2, 5),
                IsActive                  = true,
                IsDeleted                 = false,
                CreatedAt                 = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes                     = "Based on Shakespeare's tragedy Othello. " +
                                            "Premiered at La Scala, Milan. One of the greatest works of the operatic repertoire."
            }
        };

        var existingIds = await db.Repertoires
            .IgnoreQueryFilters()
            .Select(r => r.Id)
            .ToHashSetAsync();

        var toAdd = repertoires.Where(r => !existingIds.Contains(r.Id)).ToList();

        if (toAdd.Count == 0)
        {
            logger.LogDebug("DatabaseSeeder: all repertoires already exist. Skipping repertoire seed.");
            return;
        }

        await db.Repertoires.AddRangeAsync(toAdd);
        await db.SaveChangesAsync();

        logger.LogInformation(
            "DatabaseSeeder: {Count} repertoire(s) seeded: {Titles}.",
            toAdd.Count,
            string.Join(", ", toAdd.Select(r => r.Title)));
    }

    // ═════════════════════════════════════════════════════════════════════════
    // STEP 5 – REPERTOIRE ROLES
    // ═════════════════════════════════════════════════════════════════════════

    private static async Task SeedRepertoireRolesAsync(TheatreDbContext db, ILogger logger)
    {
        var roles = new List<RepertoireRole>
        {
            // ── Koroğlu roles ──────────────────────────────────────────────────
            new()
            {
                Id              = RoleIds.Nigar,
                RepertoireId    = RepertoireIds.Koroglu,
                RoleName        = "Nigar",
                RoleType        = "Soprano",
                ImportanceTier  = "Principal",
                IsDeleted       = false,
                CreatedAt       = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes           = "Koroğlu's devoted wife. Lyric soprano. " +
                                  "Requires strong middle register and dramatic presence."
            },
            new()
            {
                Id              = RoleIds.HasanXan,
                RepertoireId    = RepertoireIds.Koroglu,
                RoleName        = "Həsən xan",
                RoleType        = "Baritone",
                ImportanceTier  = "Principal",
                IsDeleted       = false,
                CreatedAt       = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes           = "The main antagonist. Dramatic baritone. " +
                                  "Demands powerful voice projection and stage authority."
            },

            // ── Otello roles ──────────────────────────────────────────────────
            new()
            {
                Id              = RoleIds.OtelloRole,
                RepertoireId    = RepertoireIds.Otello,
                RoleName        = "Otello",
                RoleType        = "Dramatic Tenor",
                ImportanceTier  = "Principal",
                IsDeleted       = false,
                CreatedAt       = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes           = "Title role. Spinto / dramatic tenor. " +
                                  "One of the most demanding tenor roles in the repertoire. " +
                                  "Requires exceptional stamina and emotional range."
            },
            new()
            {
                Id              = RoleIds.Desdemona,
                RepertoireId    = RepertoireIds.Otello,
                RoleName        = "Desdemona",
                RoleType        = "Soprano",
                ImportanceTier  = "Principal",
                IsDeleted       = false,
                CreatedAt       = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Notes           = "Otello's faithful wife. Lyric soprano. " +
                                  "The Willow Song and Ave Maria are signature arias."
            }
        };

        var existingIds = await db.RepertoireRoles
            .IgnoreQueryFilters()
            .Select(r => r.Id)
            .ToHashSetAsync();

        var toAdd = roles.Where(r => !existingIds.Contains(r.Id)).ToList();

        if (toAdd.Count == 0)
        {
            logger.LogDebug("DatabaseSeeder: all repertoire roles already exist. Skipping.");
            return;
        }

        await db.RepertoireRoles.AddRangeAsync(toAdd);
        await db.SaveChangesAsync();

        logger.LogInformation(
            "DatabaseSeeder: {Count} repertoire role(s) seeded: {Names}.",
            toAdd.Count,
            string.Join(", ", toAdd.Select(r => $"{r.RoleName} ({r.RoleType})")));
    }
}
