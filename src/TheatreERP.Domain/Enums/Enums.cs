namespace TheatreERP.Domain.Enums;

/// <summary>
/// Defines the role a user can hold within the Theatre ERP.
/// Drives RBAC policy evaluation at every API boundary.
/// </summary>
public enum UserRole
{
    /// <summary>Full system access – manages users, rooms, and all schedules.</summary>
    Administrator = 1,

    /// <summary>Leads rehearsals; can create and modify sessions assigned to them.</summary>
    Conductor = 2,

    /// <summary>Plans productions and rehearsal programmes.</summary>
    Director = 3,

    /// <summary>Performer – can view their own schedule and participation records.</summary>
    Artist = 4,

    /// <summary>Administrative staff – read-only access across the system.</summary>
    Staff = 5
}

/// <summary>
/// Represents the full lifecycle state of a single rehearsal session.
/// The approval workflow is:
/// Pending → Approved → InProgress → Completed
///            ↘ Rejected
/// Any non-Completed state → Cancelled | Postponed
/// </summary>
public enum RehearsalStatus
{
    /// <summary>Newly created; awaiting an admin/director approval.</summary>
    Pending = 1,

    /// <summary>Approved by an authorised user; ready to be scheduled.</summary>
    Approved = 2,

    /// <summary>Rejected by an authorised user; cannot proceed.</summary>
    Rejected = 3,

    /// <summary>Session is currently in progress.</summary>
    InProgress = 4,

    /// <summary>Session finished successfully.</summary>
    Completed = 5,

    /// <summary>Cancelled before it started; stores a reason.</summary>
    Cancelled = 6,

    /// <summary>Postponed to a later date; can be rescheduled.</summary>
    Postponed = 7
}
