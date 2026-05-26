using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Interfaces;
using TheatreERP.Infrastructure.Data;
using TheatreERP.Infrastructure.Identity;
using TheatreERP.Infrastructure.JWT;
using TheatreERP.Infrastructure.Repositories;
using TheatreERP.Infrastructure.SignalR;
using TheatreERP.Infrastructure.Notifications;

namespace TheatreERP.Infrastructure;

/// <summary>
/// Extension method that registers all Infrastructure-layer services.
/// Call from <c>Program.cs</c>: <c>builder.Services.AddInfrastructure(config)</c>.
/// </summary>
public static class InfrastructureServiceRegistration
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration          configuration)
    {
        // ── Database ──────────────────────────────────────────────────────────
        services.AddDbContext<TheatreDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(TheatreDbContext).Assembly.FullName);
                    npgsql.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }));

        // ── ASP.NET Core Identity ─────────────────────────────────────────────
        services.AddIdentity<AppUser, IdentityRole>(options =>
        {
            // Password policy
            options.Password.RequireDigit           = true;
            options.Password.RequiredLength         = 8;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequireUppercase        = true;
            options.Password.RequireLowercase        = true;

            // Lockout
            options.Lockout.DefaultLockoutTimeSpan  = TimeSpan.FromMinutes(15);
            options.Lockout.MaxFailedAccessAttempts  = 5;
            options.Lockout.AllowedForNewUsers        = true;

            // User
            options.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<TheatreDbContext>()
        .AddDefaultTokenProviders();

        // ── JWT Settings (bind from config) ───────────────────────────────────
        var jwtSection = configuration.GetSection(JwtSettings.SectionName);
        services.Configure<JwtSettings>(jwtSection);
        var jwtSettings = jwtSection.Get<JwtSettings>()!;

        // ── JWT Authentication ────────────────────────────────────────────────
        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer           = true,
                    ValidateAudience         = true,
                    ValidateLifetime         = true,
                    ValidateIssuerSigningKey  = true,
                    ValidIssuer              = jwtSettings.Issuer,
                    ValidAudience            = jwtSettings.Audience,
                    IssuerSigningKey         = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtSettings.Secret)),
                    ClockSkew                = TimeSpan.Zero  // no tolerance for expired tokens
                };

                // Surface detailed error messages in development
                options.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = context =>
                    {
                        if (context.Exception is SecurityTokenExpiredException)
                            context.Response.Headers.Append("Token-Expired", "true");
                        return Task.CompletedTask;
                    }
                };
            });

        // ── Authorization Policies ────────────────────────────────────────────
        services.AddAuthorization(options =>
        {
            options.AddPolicy("AdminOnly", p =>
                p.RequireRole("Administrator"));

            options.AddPolicy("AdminOrDirector", p =>
                p.RequireRole("Administrator", "Director"));

            options.AddPolicy("ConductorOrAbove", p =>
                p.RequireRole("Administrator", "Director", "Conductor"));

            options.AddPolicy("AuthenticatedUser", p =>
                p.RequireAuthenticatedUser());
        });

        // ── Application services ──────────────────────────────────────────────
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRehearsalNotifier, RehearsalNotifier>();
        services.AddScoped<INotificationService, NullNotificationService>();

        // ── Repository + Unit of Work ─────────────────────────────────────────
        services.AddScoped(typeof(IRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IRehearsalRepository, RehearsalRepository>();
        services.AddScoped<IRoomRepository, RoomRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
