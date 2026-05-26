using MediatR;

namespace TheatreERP.Application.Common.Events;

// ═════════════════════════════════════════════════════════════════════════════
// BASE DOMAIN EVENT
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Marker base record for all domain events published through MediatR.
/// Using <c>INotification</c> lets multiple independent handlers react to
/// a single event without the publisher knowing about any of them —
/// the classic Observer pattern wired through the DI container.
/// </summary>
public abstract record DomainEvent : INotification
{
    /// <summary>UTC timestamp when the event was raised.</summary>
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
}

// ═════════════════════════════════════════════════════════════════════════════
// REHEARSAL DOMAIN EVENTS
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Published after a rehearsal transitions to <c>Approved</c> status.
/// Carries everything downstream handlers need without forcing them to
/// re-query the database.
/// </summary>
public sealed record RehearsalApprovedEvent(
    Guid   RehearsalId,
    string Title,
    DateTime StartTime,
    string ConductorId,
    IReadOnlyList<string> ParticipantUserIds
) : DomainEvent;

/// <summary>Published after a rehearsal is rejected.</summary>
public sealed record RehearsalRejectedEvent(
    Guid   RehearsalId,
    string Title,
    DateTime StartTime,
    string ConductorId,
    string RejectionReason,
    IReadOnlyList<string> ParticipantUserIds
) : DomainEvent;

/// <summary>Published after a rehearsal is cancelled.</summary>
public sealed record RehearsalCancelledEvent(
    Guid   RehearsalId,
    string Title,
    DateTime StartTime,
    string ConductorId,
    string CancellationReason,
    IReadOnlyList<string> ParticipantUserIds
) : DomainEvent;

/// <summary>Published after a rehearsal status changes for any other reason.</summary>
public sealed record RehearsalStatusChangedEvent(
    Guid   RehearsalId,
    string NewStatus,
    string ConductorId,
    IReadOnlyList<string> ParticipantUserIds
) : DomainEvent;
