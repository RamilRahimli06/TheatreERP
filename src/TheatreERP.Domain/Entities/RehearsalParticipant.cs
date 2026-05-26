namespace TheatreERP.Domain.Entities;

/// <summary>
/// Join entity that materialises the many-to-many relationship between
/// <see cref="Rehearsal"/> and <see cref="AppUser"/>.
/// Also captures which <see cref="RepertoireRole"/> the artist rehearses
/// in this specific session, and tracks attendance.
/// </summary>
public sealed class RehearsalParticipant
{
    // --- Composite primary key ---

    /// <summary>FK to the parent rehearsal.</summary>
    public Guid RehearsalId { get; set; }

    /// <summary>FK to the participating user (artist).</summary>
    public string UserId { get; set; } = string.Empty;

    // --- Additional payload ---

    /// <summary>
    /// Optional FK to the <see cref="RepertoireRole"/> this artist rehearses here.
    /// Null means the participant has not been assigned a specific role yet.
    /// </summary>
    public Guid? RepertoireRoleId { get; set; }

    /// <summary>
    /// Attendance status.
    /// <c>true</c> = attended, <c>false</c> = absent, <c>null</c> = not yet recorded.
    /// </summary>
    public bool? Attended { get; set; }

    /// <summary>Per-participant notes logged by the conductor after the session.</summary>
    public string? Notes { get; set; }

    /// <summary>UTC timestamp when the participant was added to the session.</summary>
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    // --- Navigation ---

    /// <summary>Parent rehearsal.</summary>
    public Rehearsal Rehearsal { get; set; } = null!;

    /// <summary>Participating user.</summary>
    public AppUser User { get; set; } = null!;

    /// <summary>Role being rehearsed (may be null).</summary>
    public RepertoireRole? RepertoireRole { get; set; }
}
