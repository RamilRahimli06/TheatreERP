namespace TheatreERP.Domain.Entities;

/// <summary>
/// A production in the theatre's active repertoire.
/// Represents an opera, ballet, or operetta that the company performs.
/// </summary>
public sealed class Repertoire : BaseEntity
{
    /// <summary>Title of the work, e.g. "La Traviata", "Swan Lake".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Composer's full name.</summary>
    public string? Composer { get; set; }

    /// <summary>Genre label, e.g. "Opera", "Ballet", "Operetta".</summary>
    public string Genre { get; set; } = string.Empty;

    /// <summary>Number of acts in the production.</summary>
    public int ActCount { get; set; }

    /// <summary>Approximate running time in minutes (excluding intervals).</summary>
    public int ApproximateDurationMinutes { get; set; }

    /// <summary>Librettist's full name.</summary>
    public string? Librettist { get; set; }

    /// <summary>Date of the world premiere.</summary>
    public DateOnly? PremiereDate { get; set; }

    /// <summary>Whether this title is currently in the active schedule.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Director's notes or staging remarks.</summary>
    public string? Notes { get; set; }

    // --- Navigation ---

    /// <summary>Cast roles defined for this production.</summary>
    public ICollection<RepertoireRole> Roles { get; set; } = new List<RepertoireRole>();

    /// <summary>Rehearsals planned for this production.</summary>
    public ICollection<Rehearsal> Rehearsals { get; set; } = new List<Rehearsal>();
}
