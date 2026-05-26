using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Application.Features.Rooms.Commands;

namespace TheatreERP.WebAPI.Controllers;

/// <summary>Manages rehearsal rooms and their availability.</summary>
[Tags("Rooms")]
[Authorize]
public sealed class RoomsController : BaseApiController
{
    // ── GET /api/rooms ────────────────────────────────────────────────────────

    /// <summary>Returns a paginated list of rooms.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<RoomDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRooms(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken ct = default)
    {
        var result = await Mediator.Send(
            new GetRoomsQuery(new PaginationRequest(pageNumber, pageSize)), ct);
        return Ok(result);
    }

    // ── GET /api/rooms/{id} ───────────────────────────────────────────────────

    /// <summary>Returns a single room by ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<RoomDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new GetRoomByIdQuery(id), ct);
        return Ok(result);
    }

    // ── GET /api/rooms/available ──────────────────────────────────────────────

    /// <summary>Returns rooms with no booking conflicts in the given time window.</summary>
    [HttpGet("available")]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<RoomDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAvailable(
        [FromQuery] DateTime start,
        [FromQuery] DateTime end,
        CancellationToken ct)
    {
        var result = await Mediator.Send(
            new GetAvailableRoomsQuery(new DateRangeRequest(start, end)), ct);
        return Ok(result);
    }

    // ── POST /api/rooms ───────────────────────────────────────────────────────

    /// <summary>Creates a new room. Restricted to Administrators.</summary>
    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(typeof(ApiResponse<RoomDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateRoomRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new CreateRoomCommand(request), ct);
        return CreatedAtAction(nameof(GetById),
            new { id = result.Data!.Id }, result);
    }

    // ── PUT /api/rooms/{id} ───────────────────────────────────────────────────

    /// <summary>Updates an existing room. Restricted to Administrators.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(typeof(ApiResponse<RoomDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateRoomRequest request,
        CancellationToken ct)
    {
        if (id != request.Id)
            return BadRequest("Route ID and body ID must match.");

        var result = await Mediator.Send(new UpdateRoomCommand(request), ct);
        return Ok(result);
    }

    // ── DELETE /api/rooms/{id} ────────────────────────────────────────────────

    /// <summary>Soft-deletes a room. Restricted to Administrators.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new DeleteRoomCommand(id), ct);
        return Ok(result);
    }
}
