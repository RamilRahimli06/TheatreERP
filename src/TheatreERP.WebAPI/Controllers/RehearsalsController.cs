using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Application.Features.Rehearsals.Commands;
using TheatreERP.Application.Features.Rehearsals.Queries;
using TheatreERP.Domain.Enums;

namespace TheatreERP.WebAPI.Controllers;

/// <summary>
/// Manages the full rehearsal lifecycle: create → approve/reject → start → complete.
/// All endpoints require a valid JWT unless marked otherwise.
/// </summary>
[Tags("Rehearsals")]
[Authorize]
public sealed class RehearsalsController : BaseApiController
{
    private readonly ICurrentUser _currentUser;

    public RehearsalsController(ICurrentUser currentUser)
        => _currentUser = currentUser;

    // ── GET /api/rehearsals ───────────────────────────────────────────────────

    /// <summary>
    /// Returns a paginated list of rehearsals.
    /// Supports search by title/production, status filter, and conductor filter.
    /// Includes room and participant summary data.
    /// </summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Items per page, max 100 (default: 20).</param>
    /// <param name="search">Optional free-text search on title or production name.</param>
    /// <param name="status">Optional status filter.</param>
    /// <param name="conductorId">Optional filter by conductor user ID.</param>
    /// <response code="200">Paged list returned.</response>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<RehearsalSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRehearsals(
        [FromQuery] int             pageNumber  = 1,
        [FromQuery] int             pageSize    = 20,
        [FromQuery] string?         search      = null,
        [FromQuery] RehearsalStatus? status     = null,
        [FromQuery] string?         conductorId = null,
        CancellationToken ct = default)
    {
        var query = new GetRehearsalsQuery(
            new PaginationRequest(pageNumber, pageSize, search),
            status,
            conductorId);

        var result = await Mediator.Send(query, ct);
        return Ok(result);
    }

    // ── GET /api/rehearsals/{id} ──────────────────────────────────────────────

    /// <summary>
    /// Returns full rehearsal details including room, repertoire, conductor,
    /// and all assigned participants with their roles.
    /// </summary>
    /// <param name="id">Rehearsal GUID.</param>
    /// <response code="200">Rehearsal detail returned.</response>
    /// <response code="404">Rehearsal not found.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<RehearsalDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new GetRehearsalByIdQuery(id), ct);
        return Ok(result);
    }

    // ── GET /api/rehearsals/schedule ─────────────────────────────────────────

    /// <summary>Returns all rehearsals within a date range for calendar rendering.</summary>
    /// <param name="start">Range start (UTC).</param>
    /// <param name="end">Range end (UTC).</param>
    /// <response code="200">List of rehearsal summaries in window.</response>
    [HttpGet("schedule")]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<RehearsalSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSchedule(
        [FromQuery] DateTime start,
        [FromQuery] DateTime end,
        CancellationToken ct)
    {
        var result = await Mediator.Send(
            new GetRehearsalsByDateRangeQuery(new DateRangeRequest(start, end)), ct);
        return Ok(result);
    }

    // ── GET /api/rehearsals/my ────────────────────────────────────────────────

    /// <summary>Returns all rehearsals the current user participates in.</summary>
    /// <response code="200">Artist's rehearsal list returned.</response>
    [HttpGet("my")]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<RehearsalSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyRehearsals(CancellationToken ct)
    {
        var result = await Mediator.Send(new GetMyRehearsalsQuery(_currentUser.UserId!), ct);
        return Ok(result);
    }

    // ── POST /api/rehearsals ──────────────────────────────────────────────────

    /// <summary>
    /// Creates a new rehearsal session.
    /// The new rehearsal is created with <c>Pending</c> status and must be
    /// approved by an Administrator or Director before it can run.
    /// </summary>
    /// <response code="201">Rehearsal created with Pending status.</response>
    /// <response code="400">Validation errors.</response>
    /// <response code="404">Room or repertoire not found.</response>
    /// <response code="409">Room is already booked for the requested time slot.</response>
    [HttpPost]
    [Authorize(Policy = "ConductorOrAbove")]
    [ProducesResponseType(typeof(ApiResponse<RehearsalDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateRehearsalRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new CreateRehearsalCommand(request), ct);
        return CreatedAtAction(nameof(GetById),
            new { id = result.Data!.Id }, result);
    }

    // ── PUT /api/rehearsals/{id} ──────────────────────────────────────────────

    /// <summary>
    /// Updates a rehearsal that is still in <c>Pending</c> status.
    /// After approval, edits are not permitted.
    /// </summary>
    /// <param name="id">Rehearsal GUID.</param>
    /// <response code="200">Rehearsal updated.</response>
    /// <response code="400">Validation errors.</response>
    /// <response code="404">Rehearsal not found.</response>
    /// <response code="409">New time slot conflicts with an existing booking.</response>
    /// <response code="422">Cannot edit an approved or in-progress rehearsal.</response>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "ConductorOrAbove")]
    [ProducesResponseType(typeof(ApiResponse<RehearsalDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateRehearsalRequest request,
        CancellationToken ct)
    {
        if (id != request.Id)
            return BadRequest("Route ID and request body ID must match.");

        var result = await Mediator.Send(new UpdateRehearsalCommand(request), ct);
        return Ok(result);
    }

    // ── PUT /api/rehearsals/{id}/approve ──────────────────────────────────────

    /// <summary>
    /// Approves a pending rehearsal.
    /// Restricted to Administrators and Directors.
    /// </summary>
    /// <param name="id">Rehearsal GUID.</param>
    /// <response code="200">Rehearsal approved.</response>
    /// <response code="404">Rehearsal not found.</response>
    /// <response code="422">Rehearsal is not in Pending state.</response>
    [HttpPut("{id:guid}/approve")]
    [Authorize(Policy = "AdminOrDirector")]
    [ProducesResponseType(typeof(ApiResponse<RehearsalDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new ApproveRehearsalCommand(id), ct);
        return Ok(result);
    }

    // ── PUT /api/rehearsals/{id}/reject ───────────────────────────────────────

    /// <summary>
    /// Rejects a pending rehearsal and records the reason.
    /// Restricted to Administrators and Directors.
    /// </summary>
    /// <param name="id">Rehearsal GUID.</param>
    /// <response code="200">Rehearsal rejected.</response>
    /// <response code="400">Missing rejection reason.</response>
    /// <response code="404">Rehearsal not found.</response>
    /// <response code="422">Rehearsal is not in Pending state.</response>
    [HttpPut("{id:guid}/reject")]
    [Authorize(Policy = "AdminOrDirector")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectRehearsalRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new RejectRehearsalCommand(id, request.Reason), ct);
        return Ok(result);
    }

    // ── PUT /api/rehearsals/{id}/cancel ──────────────────────────────────────

    /// <summary>Cancels a rehearsal that has not yet been completed.</summary>
    /// <param name="id">Rehearsal GUID.</param>
    /// <response code="200">Rehearsal cancelled.</response>
    /// <response code="404">Rehearsal not found.</response>
    /// <response code="422">Rehearsal is already completed.</response>
    [HttpPut("{id:guid}/cancel")]
    [Authorize(Policy = "AdminOrDirector")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Cancel(
        Guid id,
        [FromBody] CancelRehearsalRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new CancelRehearsalCommand(id, request.CancellationReason), ct);
        return Ok(result);
    }

    // ── DELETE /api/rehearsals/{id} ───────────────────────────────────────────

    /// <summary>Soft-deletes a rehearsal (sets IsDeleted = true).</summary>
    /// <param name="id">Rehearsal GUID.</param>
    /// <response code="200">Rehearsal deleted.</response>
    /// <response code="404">Rehearsal not found.</response>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new DeleteRehearsalCommand(id), ct);
        return Ok(result);
    }

    // ── POST /api/rehearsals/{id}/attendance ──────────────────────────────────

    /// <summary>Records attendance for a participant after the session.</summary>
    /// <param name="id">Rehearsal GUID.</param>
    /// <response code="200">Attendance recorded.</response>
    /// <response code="404">Rehearsal or participant not found.</response>
    [HttpPost("{id:guid}/attendance")]
    [Authorize(Policy = "ConductorOrAbove")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordAttendance(
        Guid id,
        [FromBody] RecordAttendanceRequest request,
        CancellationToken ct)
    {
        // Ensure route id is used even if caller forgot to set it in body
        var safeRequest = request with { RehearsalId = id };
        var result = await Mediator.Send(new RecordAttendanceCommand(safeRequest), ct);
        return Ok(result);
    }

    // ── GET /api/rehearsals/export/pdf ────────────────────────────────────────

    /// <summary>
    /// Exports the rehearsal schedule as a downloadable PDF file.
    ///
    /// The PDF contains a professional tabular layout with:
    /// date, time, room, repertoire/roles, conductor, and status columns.
    /// Results are grouped by date and sorted chronologically.
    /// </summary>
    /// <param name="startDate">
    /// Optional start of the export window (UTC).
    /// When omitted all historical rehearsals are included.
    /// </param>
    /// <param name="endDate">
    /// Optional end of the export window (UTC).
    /// When omitted all future rehearsals are included.
    /// </param>
    /// <param name="repertoireId">
    /// Optional: restrict the export to one production.
    /// </param>
    /// <param name="roomId">
    /// Optional: restrict the export to one room.
    /// </param>
    /// <response code="200">
    /// PDF file returned as <c>application/pdf</c> attachment.
    /// </response>
    /// <response code="401">Not authenticated.</response>
    [HttpGet("export/pdf")]
    [Authorize(Policy = "ConductorOrAbove")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExportPdf(
        [FromQuery] DateTime? startDate    = null,
        [FromQuery] DateTime? endDate      = null,
        [FromQuery] Guid?     repertoireId = null,
        [FromQuery] Guid?     roomId       = null,
        CancellationToken ct = default)
    {
        var pdfBytes = await Mediator.Send(
            new ExportRehearsalsPdfQuery(startDate, endDate, repertoireId, roomId), ct);

        // Build a descriptive filename that reflects the chosen date window.
        var filename = BuildFilename(startDate, endDate);

        return File(pdfBytes, "application/pdf", filename);
    }

    // ── Private helper ────────────────────────────────────────────────────────

    private static string BuildFilename(DateTime? start, DateTime? end)
    {
        var datePart = (start, end) switch
        {
            (not null, not null) =>
                $"_{start.Value:yyyyMMdd}-{end.Value:yyyyMMdd}",
            (not null, null) =>
                $"_from_{start.Value:yyyyMMdd}",
            (null, not null) =>
                $"_to_{end.Value:yyyyMMdd}",
            _ =>
                $"_{DateTime.UtcNow:yyyyMMdd}"
        };

        return $"RehearsalSchedule{datePart}.pdf";
    }

    // ── GET /api/rehearsals/time-slots ────────────────────────────────────────

    /// <summary>
    /// Returns the standard theatre rehearsal time blocks.
    /// </summary>
    /// <remarks>
    /// This endpoint exists to prevent front-end users from entering arbitrary
    /// times and causing scheduling ambiguities. The returned time blocks
    /// represent the officially approved rehearsal windows for this theatre.
    ///
    /// Each block is:
    /// <list type="bullet">
    ///   <item><c>label</c>   – display string shown in the time-picker dropdown.</item>
    ///   <item><c>startTime</c> – HH:mm string (24-hour) for the block start.</item>
    ///   <item><c>endTime</c>   – HH:mm string (24-hour) for the block end.</item>
    /// </list>
    ///
    /// Front-end implementations should use <c>startTime</c> and <c>endTime</c>
    /// to construct full <c>DateTime</c> values when submitting a
    /// <c>CreateRehearsalRequest</c>.
    /// </remarks>
    /// <response code="200">List of standard time blocks returned.</response>
    [HttpGet("time-slots")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponse<IEnumerable<TimeSlotDto>>),
        StatusCodes.Status200OK)]
    public IActionResult GetTimeSlots()
    {
        // These are the six standard rehearsal windows approved by theatre management.
        // Stored as a compile-time constant list so they are never accidentally
        // mutated at runtime and require no database round-trip.
        var timeSlots = new List<TimeSlotDto>
        {
            new(Label: "Morning Session A",    StartTime: "10:00", EndTime: "11:30"),
            new(Label: "Morning Session B",    StartTime: "12:00", EndTime: "13:30"),
            new(Label: "Afternoon Session A",  StartTime: "14:00", EndTime: "15:30"),
            new(Label: "Afternoon Session B",  StartTime: "16:00", EndTime: "17:30"),
            new(Label: "Evening Session A",    StartTime: "18:00", EndTime: "19:30"),
            new(Label: "Evening Session B",    StartTime: "20:00", EndTime: "21:30"),
        };

        return Ok(ApiResponse<IEnumerable<TimeSlotDto>>.Success(
            timeSlots,
            $"{timeSlots.Count} standard rehearsal time block(s) returned."));
    }
}
