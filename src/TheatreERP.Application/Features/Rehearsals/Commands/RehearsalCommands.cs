using AutoMapper;
using FluentValidation;
using MediatR;
using TheatreERP.Application.Common.Events;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Enums;
using TheatreERP.Domain.Exceptions;
using TheatreERP.Domain.Interfaces;

namespace TheatreERP.Application.Features.Rehearsals.Commands;

// ═════════════════════════════════════════════════════════════════════════════
// CREATE REHEARSAL  (Status defaults to Pending)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Schedules a new rehearsal session.
/// The new record is always created with <see cref="RehearsalStatus.Pending"/>
/// and must be approved by an authorised user before it can run.
/// </summary>
public record CreateRehearsalCommand(CreateRehearsalRequest Request)
    : IRequest<ApiResponse<RehearsalDto>>;

public sealed class CreateRehearsalCommandHandler
    : IRequestHandler<CreateRehearsalCommand, ApiResponse<RehearsalDto>>
{
    private readonly IUnitOfWork  _uow;
    private readonly IMapper      _mapper;
    private readonly ICurrentUser _currentUser;

    public CreateRehearsalCommandHandler(
        IUnitOfWork uow, IMapper mapper, ICurrentUser currentUser)
    {
        _uow         = uow;
        _mapper      = mapper;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RehearsalDto>> Handle(
        CreateRehearsalCommand command, CancellationToken ct)
    {
        var req = command.Request;

        var room = await _uow.Rooms.GetByIdAsync(req.RoomId, ct)
            ?? throw new NotFoundException(nameof(Room), req.RoomId);

        _ = await _uow.Repertoires.GetByIdAsync(req.RepertoireId, ct)
            ?? throw new NotFoundException(nameof(Repertoire), req.RepertoireId);

        if (await _uow.Rehearsals.HasRoomConflictAsync(
                req.RoomId, req.StartTime, req.EndTime, null, ct))
            throw new ScheduleConflictException(room.Name, req.StartTime, req.EndTime);

        var rehearsal = new Rehearsal
        {
            Title         = req.Title,
            StartTime     = req.StartTime,
            EndTime       = req.EndTime,
            RehearsalType = req.RehearsalType,
            RoomId        = req.RoomId,
            RepertoireId  = req.RepertoireId,
            ConductorId   = req.ConductorId,
            Notes         = req.Notes,
            Status        = RehearsalStatus.Pending,
            CreatedBy     = _currentUser.UserId
        };

        if (req.Participants?.Any() == true)
        {
            foreach (var p in req.Participants)
            {
                rehearsal.Participants.Add(new RehearsalParticipant
                {
                    UserId           = p.UserId,
                    RepertoireRoleId = p.RepertoireRoleId
                });
            }
        }

        await _uow.Rehearsals.AddAsync(rehearsal, ct);
        await _uow.SaveChangesAsync(ct);

        var created = await _uow.Rehearsals.GetWithParticipantsAsync(rehearsal.Id, ct);
        return ApiResponse<RehearsalDto>.Success(
            _mapper.Map<RehearsalDto>(created),
            "Rehearsal created with status Pending. It must be approved before it can run.");
    }
}

public sealed class CreateRehearsalCommandValidator : AbstractValidator<CreateRehearsalCommand>
{
    public CreateRehearsalCommandValidator()
    {
        RuleFor(x => x.Request.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(200).WithMessage("Title must not exceed 200 characters.");

        RuleFor(x => x.Request.StartTime)
            .NotEmpty().WithMessage("Start time is required.")
            .GreaterThan(DateTime.UtcNow).WithMessage("Start time must be in the future.");

        RuleFor(x => x.Request.EndTime)
            .NotEmpty().WithMessage("End time is required.")
            .GreaterThan(x => x.Request.StartTime)
            .WithMessage("End time must be after start time.");

        RuleFor(x => x.Request)
            .Must(r => (r.EndTime - r.StartTime).TotalMinutes >= 30)
            .WithMessage("A rehearsal session must be at least 30 minutes long.");

        RuleFor(x => x.Request)
            .Must(r => (r.EndTime - r.StartTime).TotalHours <= 8)
            .WithMessage("A single rehearsal session cannot exceed 8 hours.");

        RuleFor(x => x.Request.RehearsalType)
            .NotEmpty().WithMessage("Rehearsal type is required.")
            .MaximumLength(100);

        RuleFor(x => x.Request.RoomId)
            .NotEmpty().WithMessage("A room must be selected.");

        RuleFor(x => x.Request.RepertoireId)
            .NotEmpty().WithMessage("A repertoire production must be selected.");

        RuleFor(x => x.Request.ConductorId)
            .NotEmpty().WithMessage("A conductor must be assigned.");

        RuleFor(x => x.Request.Notes)
            .MaximumLength(4000)
            .When(x => x.Request.Notes is not null);
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// APPROVE REHEARSAL  (Pending → Approved)
// After the DB commit, publishes RehearsalApprovedEvent so the event
// handlers dispatch SignalR and FCM notifications independently.
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Approves a pending rehearsal and dispatches real-time + push notifications.
/// Only Administrators and Directors may invoke this command (enforced at controller level).
/// </summary>
public record ApproveRehearsalCommand(Guid RehearsalId) : IRequest<ApiResponse<RehearsalDto>>;

public sealed class ApproveRehearsalCommandHandler
    : IRequestHandler<ApproveRehearsalCommand, ApiResponse<RehearsalDto>>
{
    private readonly IUnitOfWork  _uow;
    private readonly IMapper      _mapper;
    private readonly ICurrentUser _currentUser;
    private readonly IPublisher   _publisher;

    public ApproveRehearsalCommandHandler(
        IUnitOfWork  uow,
        IMapper      mapper,
        ICurrentUser currentUser,
        IPublisher   publisher)
    {
        _uow         = uow;
        _mapper      = mapper;
        _currentUser = currentUser;
        _publisher   = publisher;
    }

    public async Task<ApiResponse<RehearsalDto>> Handle(
        ApproveRehearsalCommand command, CancellationToken ct)
    {
        // ── 1. Load with participants so we have all user IDs in one round-trip ─
        var rehearsal = await _uow.Rehearsals.GetWithParticipantsAsync(command.RehearsalId, ct)
            ?? throw new NotFoundException(nameof(Rehearsal), command.RehearsalId);

        // ── 2. Domain transition (guards inside entity) ────────────────────────
        rehearsal.Approve();
        rehearsal.UpdatedAt = DateTime.UtcNow;
        rehearsal.UpdatedBy = _currentUser.UserId;

        await _uow.Rehearsals.UpdateAsync(rehearsal, ct);
        await _uow.SaveChangesAsync(ct);

        // ── 3. Collect participant IDs BEFORE async fan-out ────────────────────
        var participantIds = rehearsal.Participants
            .Select(p => p.UserId)
            .Distinct()
            .ToList()
            .AsReadOnly();

        // ── 4. Publish domain event – SignalR + FCM handled by dedicated handlers
        //       Publish is fire-and-continue: failures are caught inside each handler.
        await _publisher.Publish(new RehearsalApprovedEvent(
            RehearsalId:          rehearsal.Id,
            Title:                rehearsal.Title,
            StartTime:            rehearsal.StartTime,
            ConductorId:          rehearsal.ConductorId,
            ParticipantUserIds:   participantIds), ct);

        var updated = await _uow.Rehearsals.GetWithParticipantsAsync(rehearsal.Id, ct);
        return ApiResponse<RehearsalDto>.Success(
            _mapper.Map<RehearsalDto>(updated), "Rehearsal approved successfully.");
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// REJECT REHEARSAL  (Pending → Rejected)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Rejects a pending rehearsal, records the reason, and notifies all parties.</summary>
public record RejectRehearsalCommand(Guid RehearsalId, string Reason) : IRequest<ApiResponse>;

public sealed class RejectRehearsalCommandHandler
    : IRequestHandler<RejectRehearsalCommand, ApiResponse>
{
    private readonly IUnitOfWork  _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IPublisher   _publisher;

    public RejectRehearsalCommandHandler(
        IUnitOfWork uow, ICurrentUser currentUser, IPublisher publisher)
    {
        _uow         = uow;
        _currentUser = currentUser;
        _publisher   = publisher;
    }

    public async Task<ApiResponse> Handle(RejectRehearsalCommand command, CancellationToken ct)
    {
        var rehearsal = await _uow.Rehearsals.GetWithParticipantsAsync(command.RehearsalId, ct)
            ?? throw new NotFoundException(nameof(Rehearsal), command.RehearsalId);

        rehearsal.Reject(command.Reason);
        rehearsal.UpdatedAt = DateTime.UtcNow;
        rehearsal.UpdatedBy = _currentUser.UserId;

        await _uow.Rehearsals.UpdateAsync(rehearsal, ct);
        await _uow.SaveChangesAsync(ct);

        var participantIds = rehearsal.Participants
            .Select(p => p.UserId).Distinct().ToList().AsReadOnly();

        await _publisher.Publish(new RehearsalRejectedEvent(
            RehearsalId:         rehearsal.Id,
            Title:               rehearsal.Title,
            StartTime:           rehearsal.StartTime,
            ConductorId:         rehearsal.ConductorId,
            RejectionReason:     command.Reason,
            ParticipantUserIds:  participantIds), ct);

        return ApiResponse.Success("Rehearsal rejected.");
    }
}

public sealed class RejectRehearsalCommandValidator : AbstractValidator<RejectRehearsalCommand>
{
    public RejectRehearsalCommandValidator()
    {
        RuleFor(x => x.RehearsalId).NotEmpty().WithMessage("Rehearsal ID is required.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("A rejection reason is required.")
            .MaximumLength(500).WithMessage("Reason must not exceed 500 characters.");
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// UPDATE REHEARSAL  (only while Pending)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Updates a Pending rehearsal. Once approved, edits require a new submission.
/// </summary>
public record UpdateRehearsalCommand(UpdateRehearsalRequest Request)
    : IRequest<ApiResponse<RehearsalDto>>;

public sealed class UpdateRehearsalCommandHandler
    : IRequestHandler<UpdateRehearsalCommand, ApiResponse<RehearsalDto>>
{
    private readonly IUnitOfWork  _uow;
    private readonly IMapper      _mapper;
    private readonly ICurrentUser _currentUser;

    public UpdateRehearsalCommandHandler(
        IUnitOfWork uow, IMapper mapper, ICurrentUser currentUser)
    {
        _uow         = uow;
        _mapper      = mapper;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RehearsalDto>> Handle(
        UpdateRehearsalCommand command, CancellationToken ct)
    {
        var req = command.Request;

        var rehearsal = await _uow.Rehearsals.GetByIdAsync(req.Id, ct)
            ?? throw new NotFoundException(nameof(Rehearsal), req.Id);

        if (rehearsal.Status != RehearsalStatus.Pending)
            throw new BusinessRuleException(
                "Only Pending rehearsals can be edited. " +
                "Cancel and re-create if changes are needed after approval.");

        bool slotChanged = rehearsal.RoomId    != req.RoomId
                        || rehearsal.StartTime != req.StartTime
                        || rehearsal.EndTime   != req.EndTime;

        if (slotChanged)
        {
            var room = await _uow.Rooms.GetByIdAsync(req.RoomId, ct)
                ?? throw new NotFoundException(nameof(Room), req.RoomId);

            if (await _uow.Rehearsals.HasRoomConflictAsync(
                    req.RoomId, req.StartTime, req.EndTime, req.Id, ct))
                throw new ScheduleConflictException(room.Name, req.StartTime, req.EndTime);
        }

        rehearsal.Title         = req.Title;
        rehearsal.StartTime     = req.StartTime;
        rehearsal.EndTime       = req.EndTime;
        rehearsal.RehearsalType = req.RehearsalType;
        rehearsal.RoomId        = req.RoomId;
        rehearsal.RepertoireId  = req.RepertoireId;
        rehearsal.ConductorId   = req.ConductorId;
        rehearsal.Notes         = req.Notes;
        rehearsal.UpdatedAt     = DateTime.UtcNow;
        rehearsal.UpdatedBy     = _currentUser.UserId;

        await _uow.Rehearsals.UpdateAsync(rehearsal, ct);
        await _uow.SaveChangesAsync(ct);

        var updated = await _uow.Rehearsals.GetWithParticipantsAsync(rehearsal.Id, ct);
        return ApiResponse<RehearsalDto>.Success(
            _mapper.Map<RehearsalDto>(updated), "Rehearsal updated successfully.");
    }
}

public sealed class UpdateRehearsalCommandValidator : AbstractValidator<UpdateRehearsalCommand>
{
    public UpdateRehearsalCommandValidator()
    {
        RuleFor(x => x.Request.Id).NotEmpty();
        RuleFor(x => x.Request.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.StartTime).NotEmpty();
        RuleFor(x => x.Request.EndTime)
            .GreaterThan(x => x.Request.StartTime)
            .WithMessage("End time must be after start time.");
        RuleFor(x => x.Request.RoomId).NotEmpty();
        RuleFor(x => x.Request.RepertoireId).NotEmpty();
        RuleFor(x => x.Request.ConductorId).NotEmpty();
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// CANCEL REHEARSAL
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Cancels a rehearsal that has not yet been completed.</summary>
public record CancelRehearsalCommand(Guid RehearsalId, string CancellationReason)
    : IRequest<ApiResponse>;

public sealed class CancelRehearsalCommandHandler
    : IRequestHandler<CancelRehearsalCommand, ApiResponse>
{
    private readonly IUnitOfWork  _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IPublisher   _publisher;

    public CancelRehearsalCommandHandler(
        IUnitOfWork uow, ICurrentUser currentUser, IPublisher publisher)
    {
        _uow         = uow;
        _currentUser = currentUser;
        _publisher   = publisher;
    }

    public async Task<ApiResponse> Handle(CancelRehearsalCommand command, CancellationToken ct)
    {
        var rehearsal = await _uow.Rehearsals.GetWithParticipantsAsync(command.RehearsalId, ct)
            ?? throw new NotFoundException(nameof(Rehearsal), command.RehearsalId);

        rehearsal.Cancel(command.CancellationReason);
        rehearsal.UpdatedAt = DateTime.UtcNow;
        rehearsal.UpdatedBy = _currentUser.UserId;

        await _uow.Rehearsals.UpdateAsync(rehearsal, ct);
        await _uow.SaveChangesAsync(ct);

        var participantIds = rehearsal.Participants
            .Select(p => p.UserId).Distinct().ToList().AsReadOnly();

        await _publisher.Publish(new RehearsalCancelledEvent(
            RehearsalId:         rehearsal.Id,
            Title:               rehearsal.Title,
            StartTime:           rehearsal.StartTime,
            ConductorId:         rehearsal.ConductorId,
            CancellationReason:  command.CancellationReason,
            ParticipantUserIds:  participantIds), ct);

        return ApiResponse.Success("Rehearsal cancelled successfully.");
    }
}

public sealed class CancelRehearsalCommandValidator : AbstractValidator<CancelRehearsalCommand>
{
    public CancelRehearsalCommandValidator()
    {
        RuleFor(x => x.RehearsalId).NotEmpty();
        RuleFor(x => x.CancellationReason)
            .NotEmpty().WithMessage("A cancellation reason is required.")
            .MaximumLength(500);
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// DELETE REHEARSAL  (soft)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Soft-deletes a rehearsal record (sets IsDeleted = true).</summary>
public record DeleteRehearsalCommand(Guid RehearsalId) : IRequest<ApiResponse>;

public sealed class DeleteRehearsalCommandHandler
    : IRequestHandler<DeleteRehearsalCommand, ApiResponse>
{
    private readonly IUnitOfWork _uow;

    public DeleteRehearsalCommandHandler(IUnitOfWork uow) => _uow = uow;

    public async Task<ApiResponse> Handle(DeleteRehearsalCommand command, CancellationToken ct)
    {
        if (!await _uow.Rehearsals.ExistsAsync(r => r.Id == command.RehearsalId, ct))
            throw new NotFoundException(nameof(Rehearsal), command.RehearsalId);

        await _uow.Rehearsals.SoftDeleteAsync(command.RehearsalId, ct);
        await _uow.SaveChangesAsync(ct);

        return ApiResponse.Success("Rehearsal deleted successfully.");
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// RECORD ATTENDANCE
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Records whether a participant attended a rehearsal session.</summary>
public record RecordAttendanceCommand(RecordAttendanceRequest Request) : IRequest<ApiResponse>;

public sealed class RecordAttendanceCommandHandler
    : IRequestHandler<RecordAttendanceCommand, ApiResponse>
{
    private readonly IUnitOfWork _uow;

    public RecordAttendanceCommandHandler(IUnitOfWork uow) => _uow = uow;

    public async Task<ApiResponse> Handle(RecordAttendanceCommand command, CancellationToken ct)
    {
        var rehearsal = await _uow.Rehearsals
            .GetWithParticipantsAsync(command.Request.RehearsalId, ct)
            ?? throw new NotFoundException(nameof(Rehearsal), command.Request.RehearsalId);

        var participant = rehearsal.Participants
            .FirstOrDefault(p => p.UserId == command.Request.UserId)
            ?? throw new NotFoundException(
                $"User '{command.Request.UserId}' is not a participant of rehearsal '{rehearsal.Id}'.");

        participant.Attended = command.Request.Attended;
        participant.Notes    = command.Request.Notes;

        await _uow.SaveChangesAsync(ct);
        return ApiResponse.Success("Attendance recorded successfully.");
    }
}
