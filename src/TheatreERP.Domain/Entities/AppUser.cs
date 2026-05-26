using Microsoft.AspNetCore.Identity;
using TheatreERP.Domain.Enums;

namespace TheatreERP.Domain.Entities;

/// <summary>
/// Theatre ERP application user.
/// Extends ASP.NET Core <see cref="IdentityUser"/> with theatre-specific
/// profile data, refresh-token persistence, FCM device-token storage,
/// and first-login password-change enforcement.
/// </summary>
public sealed class AppUser : IdentityUser
{
    /// <summary>User's given name.</summary>
    public string FirstName { get; set; } = string.Empty;

    /// <summary>User's family name.</summary>
    public string LastName { get; set; } = string.Empty;

    /// <summary>Role held by this user inside the ERP.</summary>
    public UserRole Role { get; set; }

    /// <summary>
    /// Professional specialisation, e.g. "Soprano", "Baritone",
    /// "Ballet Master", "Principal Conductor".
    /// </summary>
    public string? Specialisation { get; set; }

    /// <summary>Whether the account is active and permitted to log in.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>UTC last-modified timestamp.</summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Soft-delete flag.</summary>
    public bool IsDeleted { get; set; } = false;

    // ── First-login security enforcement ──────────────────────────────────────

    /// <summary>
    /// Indicates whether the user is logging in for the first time using
    /// their administrator-assigned default password.
    ///
    /// <para>Security contract:</para>
    /// <list type="bullet">
    ///   <item>Defaults to <c>true</c> for every new account created by an admin.</item>
    ///   <item>When <c>true</c>, the login endpoint MUST NOT issue a JWT or refresh token.
    ///         It returns a <c>MustChangePassword</c> flag instead.</item>
    ///   <item>Is set to <c>false</c> only by <c>ChangeDefaultPasswordCommandHandler</c>
    ///         after the user has successfully replaced their temporary password.</item>
    /// </list>
    /// </summary>
    public bool IsFirstLogin { get; set; } = true;

    // ── Refresh token ──────────────────────────────────────────────────────────

    /// <summary>Opaque server-side refresh token value.</summary>
    public string? RefreshToken { get; set; }

    /// <summary>UTC expiry of the current refresh token.</summary>
    public DateTime? RefreshTokenExpiresAt { get; set; }

    // ── Firebase Cloud Messaging ───────────────────────────────────────────────

    /// <summary>
    /// FCM registration token provided by the client app on login.
    /// Nullable – users without a registered mobile device have no token,
    /// and push notifications are silently skipped for them.
    /// </summary>
    public string? DeviceToken { get; set; }

    // ── Navigation properties ──────────────────────────────────────────────────

    /// <summary>Rehearsals for which this user is the assigned conductor.</summary>
    public ICollection<Rehearsal> ConductedRehearsals { get; set; } = new List<Rehearsal>();

    /// <summary>Rehearsal participation records for this user.</summary>
    public ICollection<RehearsalParticipant> RehearsalParticipations { get; set; }
        = new List<RehearsalParticipant>();

    // ── Computed properties ────────────────────────────────────────────────────

    /// <summary>Returns the user's full display name.</summary>
    public string FullName => $"{FirstName} {LastName}".Trim();
}
