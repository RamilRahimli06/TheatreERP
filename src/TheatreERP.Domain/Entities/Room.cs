namespace TheatreERP.Domain.Entities;

/// <summary>
/// A physical rehearsal space inside the theatre building.
/// Rooms are bookable for one rehearsal at a time;
/// the scheduling engine enforces conflict detection.
/// </summary>
public sealed class Room : BaseEntity
{
    /// <summary>Display name, e.g. "Main Stage", "Ballet Studio A".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Physical location description, e.g. "Floor 2 – East Wing".</summary>
    public string? Location { get; set; }

    /// <summary>Maximum number of participants the room can accommodate.</summary>
    public int Capacity { get; set; }

    /// <summary>
    /// Free-text list of available equipment stored as a JSON string,
    /// e.g. piano, mirrors, lighting rig.
    /// </summary>
    public string? Equipment { get; set; }

    /// <summary>Whether the room is currently available for booking.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Optional internal notes for the facilities team.</summary>
    public string? Notes { get; set; }

    // --- Navigation ---

    /// <summary>All rehearsals scheduled in this room.</summary>
    public ICollection<Rehearsal> Rehearsals { get; set; } = new List<Rehearsal>();
}
