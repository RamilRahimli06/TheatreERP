using TheatreERP.Domain.Enums;

namespace TheatreERP.Application.DTOs;

public record LoginRequest(string Email, string Password);

public record RegisterRequest(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    UserRole Role,
    string? Specialisation = null);

public record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    UserDto User);

public record RefreshTokenRequest(string RefreshToken);

public record ChangeDefaultPasswordRequest(
    string Email,
    string CurrentPassword,
    string NewPassword,
    string ConfirmPassword);

public record FirstLoginResponse(bool MustChangePassword, string Message);

public record UserDto(
    string Id,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    UserRole Role,
    string RoleName,
    string? Specialisation,
    bool IsActive);

// =====================================================================
// ROOM DTOs
// =====================================================================

/// <summary>Read-only room DTO.</summary>
public record RoomDto(
    Guid Id,
    string Name,
    string? Location,
    int Capacity,
    string? Equipment,
    bool IsActive,
    string? Notes,
    DateTime CreatedAt);

/// <summary>Payload for creating a new room.</summary>
public record CreateRoomRequest(
    string Name,
    string? Location,
    int Capacity,
    string? Equipment,
    string? Notes);

/// <summary>Payload for updating an existing room.</summary>
public record UpdateRoomRequest(
    Guid Id,
    string Name,
    string? Location,
    int Capacity,
    string? Equipment,
    bool IsActive,
    string? Notes);

// =====================================================================
// REPERTOIRE DTOs
// =====================================================================

/// <summary>Read-only repertoire DTO including its cast roles.</summary>
public record RepertoireDto(
    Guid Id,
    string Title,
    string? Composer,
    string Genre,
    int ActCount,
    int ApproximateDurationMinutes,
    string? Librettist,
    DateOnly? PremiereDate,
    bool IsActive,
    string? Notes,
    IEnumerable<RepertoireRoleDto> Roles);

/// <summary>Payload for creating a new repertoire entry.</summary>
public record CreateRepertoireRequest(
    string Title,
    string? Composer,
    string Genre,
    int ActCount,
    int ApproximateDurationMinutes,
    string? Librettist,
    DateOnly? PremiereDate,
    string? Notes);

/// <summary>Read-only repertoire role DTO.</summary>
public record RepertoireRoleDto(
    Guid Id,
    string RoleName,
    string RoleType,
    string ImportanceTier,
    string? Notes);

/// <summary>Payload for creating a role inside a repertoire.</summary>
public record CreateRepertoireRoleRequest(
    Guid RepertoireId,
    string RoleName,
    string RoleType,
    string ImportanceTier,
    string? Notes);

// =====================================================================
// REHEARSAL DTOs
// =====================================================================

/// <summary>Lightweight rehearsal summary used in list views and calendar feeds.</summary>
public record RehearsalSummaryDto(
    Guid Id,
    string Title,
    DateTime StartTime,
    DateTime EndTime,
    RehearsalStatus Status,
    string StatusName,
    string RehearsalType,
    string RoomName,
    string RepertoireTitle,
    string ConductorName);

/// <summary>Full rehearsal detail DTO including participants.</summary>
public record RehearsalDto(
    Guid Id,
    string Title,
    DateTime StartTime,
    DateTime EndTime,
    RehearsalStatus Status,
    string StatusName,
    string RehearsalType,
    string? Notes,
    string? CancellationReason,
    double DurationHours,
    RoomDto Room,
    RepertoireDto Repertoire,
    UserDto Conductor,
    IEnumerable<ParticipantDto> Participants,
    DateTime CreatedAt);

/// <summary>Payload for scheduling a new rehearsal.</summary>
public record CreateRehearsalRequest(
    string Title,
    DateTime StartTime,
    DateTime EndTime,
    string RehearsalType,
    Guid RoomId,
    Guid RepertoireId,
    string ConductorId,
    string? Notes,
    IEnumerable<AddParticipantRequest>? Participants = null);

/// <summary>Payload for updating an existing rehearsal.</summary>
public record UpdateRehearsalRequest(
    Guid Id,
    string Title,
    DateTime StartTime,
    DateTime EndTime,
    string RehearsalType,
    Guid RoomId,
    Guid RepertoireId,
    string ConductorId,
    string? Notes);

/// <summary>Participant record returned inside a rehearsal detail.</summary>
public record ParticipantDto(
    string UserId,
    string FullName,
    string? Specialisation,
    string? RoleName,
    bool? Attended,
    string? Notes);

/// <summary>Payload for adding a participant to a rehearsal.</summary>
public record AddParticipantRequest(
    string UserId,
    Guid? RepertoireRoleId = null);

/// <summary>Payload for recording attendance after a session.</summary>
public record RecordAttendanceRequest(
    Guid RehearsalId,
    string UserId,
    bool Attended,
    string? Notes = null);

/// <summary>Payload for cancelling a rehearsal.</summary>
public record CancelRehearsalRequest(Guid RehearsalId, string CancellationReason);

// =====================================================================
// QUERY PARAMETERS
// =====================================================================

/// <summary>Common paging + search parameters for list queries.</summary>
public record PaginationRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null);

/// <summary>Date-range filter used by the calendar/schedule endpoint.</summary>
public record DateRangeRequest(DateTime Start, DateTime End);

// Rehearsal action payloads
public record RejectRehearsalRequest(string Reason);

// =====================================================================
// ADMIN USER MANAGEMENT DTOs
// =====================================================================

/// <summary>
/// Payload used by administrators to create a new staff account.
/// </summary>
public record CreateUserRequest(
    string   FirstName,
    string   LastName,
    string   Email,
    string   Password,
    UserRole Role,
    string?  Specialisation = null);

/// <summary>
/// Enriched user DTO that includes IsFirstLogin flag – used in the admin panel.
/// Passwords hashes are never included.
/// </summary>
public record AdminUserDto(
    string   Id,
    string   FirstName,
    string   LastName,
    string   FullName,
    string   Email,
    UserRole Role,
    string   RoleName,
    string?  Specialisation,
    bool     IsActive,
    bool     IsFirstLogin,
    DateTime CreatedAt);

/// <summary>
/// Standard theatre rehearsal time block.
/// </summary>
public record TimeSlotDto(
    string Label,
    string StartTime,
    string EndTime);

/// <summary>
/// A single role entry for the role-selection dropdown.
/// </summary>
public record RoleOptionDto(
    int    Value,
    string Name,
    string DisplayName);

