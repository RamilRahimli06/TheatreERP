namespace TheatreERP.Domain.Entities;

/// <summary>
/// A specific character or orchestral seat within a <see cref="Repertoire"/>.
/// Examples: "Violetta" (Soprano lead), "Sparafucile" (Bass supporting).
/// Linked to <see cref="RehearsalParticipant"/> so the system knows which
/// artist rehearses which role in any given session.
/// </summary>
public sealed class RepertoireRole : BaseEntity
{
    /// <summary>Character or position name, e.g. "Violetta", "First Violin".</summary>
    public string RoleName { get; set; } = string.Empty;

    /// <summary>Voice type or instrument group, e.g. "Soprano", "Tenor", "Violin".</summary>
    public string RoleType { get; set; } = string.Empty;

    /// <summary>
    /// Importance tier: "Principal", "Supporting", or "Ensemble".
    /// </summary>
    public string ImportanceTier { get; set; } = string.Empty;

    /// <summary>Technical requirements or casting constraints.</summary>
    public string? Notes { get; set; }

    // --- Foreign key ---

    /// <summary>ID of the parent <see cref="Repertoire"/>.</summary>
    public Guid RepertoireId { get; set; }

    // --- Navigation ---

    /// <summary>The parent production this role belongs to.</summary>
    public Repertoire Repertoire { get; set; } = null!;

    /// <summary>Participation records where an artist is assigned this role.</summary>
    public ICollection<RehearsalParticipant> Participants { get; set; }
        = new List<RehearsalParticipant>();
}
