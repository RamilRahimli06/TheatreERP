using TheatreERP.Domain.Enums;

namespace TheatreERP.Domain.Entities;

/// <summary>
/// Core scheduling aggregate of the Theatre ERP.
/// Lifecycle: Pending → Approved → InProgress → Completed
///            Pending → Rejected
///            (any non-Completed) → Cancelled | Postponed
/// </summary>
public sealed class Rehearsal : BaseEntity
{
    /// <summary>Short descriptive title, e.g. "Act II Scene 1 – staging run".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>UTC start date/time.</summary>
    public DateTime StartTime { get; set; }

    /// <summary>UTC end date/time.</summary>
    public DateTime EndTime { get; set; }

    /// <summary>Current lifecycle status.</summary>
    public RehearsalStatus Status { get; set; } = RehearsalStatus.Pending;

    /// <summary>Rehearsal type label.</summary>
    public string RehearsalType { get; set; } = string.Empty;

    /// <summary>Director / conductor notes visible to all participants.</summary>
    public string? Notes { get; set; }

    /// <summary>Reason recorded when a rehearsal is cancelled or rejected.</summary>
    public string? CancellationReason { get; set; }

    // Foreign Keys
    public Guid RoomId { get; set; }
    public Guid RepertoireId { get; set; }

    /// <summary>Identity user ID of the assigned conductor.</summary>
    public string ConductorId { get; set; } = string.Empty;

    // Navigation Properties
    public Room Room { get; set; } = null!;
    public Repertoire Repertoire { get; set; } = null!;
    public AppUser Conductor { get; set; } = null!;

    public ICollection<RehearsalParticipant> Participants { get; set; }
        = new List<RehearsalParticipant>();

    // Computed Properties
    public double DurationHours => (EndTime - StartTime).TotalHours;
    public bool IsInProgress => Status == RehearsalStatus.InProgress;
    public bool CanBeApproved => Status == RehearsalStatus.Pending;
    public bool CanBeStarted => Status == RehearsalStatus.Approved;

    // Domain Methods

    public void Approve()
    {
        if (Status != RehearsalStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot approve a rehearsal with status '{Status}'.");

        Status = RehearsalStatus.Approved;
    }

    public void Reject(string reason)
    {
        if (Status != RehearsalStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot reject a rehearsal with status '{Status}'.");

        Status = RehearsalStatus.Rejected;
        CancellationReason = reason;
    }

    public void Start()
    {
        if (Status != RehearsalStatus.Approved)
            throw new InvalidOperationException(
                $"Cannot start a rehearsal with status '{Status}'.");

        Status = RehearsalStatus.InProgress;
    }

    public void Complete()
    {
        if (Status != RehearsalStatus.InProgress)
            throw new InvalidOperationException(
                $"Cannot complete a rehearsal with status '{Status}'.");

        Status = RehearsalStatus.Completed;
    }

    public void Cancel(string reason)
    {
        if (Status == RehearsalStatus.Completed)
            throw new InvalidOperationException(
                "A completed rehearsal cannot be cancelled.");

        Status = RehearsalStatus.Cancelled;
        CancellationReason = reason;
    }

    public void Postpone()
    {
        if (Status is not RehearsalStatus.Pending
            and not RehearsalStatus.Approved
            and not RehearsalStatus.InProgress)
        {
            throw new InvalidOperationException(
                $"Cannot postpone a rehearsal with status '{Status}'.");
        }

        Status = RehearsalStatus.Postponed;
    }
}
