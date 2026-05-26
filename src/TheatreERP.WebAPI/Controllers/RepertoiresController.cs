using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Application.Features.Rooms.Commands; // keep commands available

namespace TheatreERP.WebAPI.Controllers;

/// <summary>Manages the theatre's active repertoire catalogue.</summary>
[Tags("Repertoires")]
[Authorize]
public sealed class RepertoiresController : BaseApiController
{
    // ── GET /api/repertoires ──────────────────────────────────────────────────

    /// <summary>Returns a paginated list of all active productions.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<RepertoireDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRepertoires(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken ct = default)
    {
        var result = await Mediator.Send(
            new GetRepertoiresQuery(new PaginationRequest(pageNumber, pageSize)), ct);
        return Ok(result);
    }

    // ── GET /api/repertoires/{id} ─────────────────────────────────────────────

    /// <summary>Returns a production with its full cast-role list.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<RepertoireDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new GetRepertoireByIdQuery(id), ct);
        return Ok(result);
    }

    // ── POST /api/repertoires ─────────────────────────────────────────────────

    /// <summary>Adds a new production to the repertoire catalogue.</summary>
    [HttpPost]
    [Authorize(Policy = "AdminOrDirector")]
    [ProducesResponseType(typeof(ApiResponse<RepertoireDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateRepertoireRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new CreateRepertoireCommand(request), ct);
        return CreatedAtAction(nameof(GetById),
            new { id = result.Data!.Id }, result);
    }
}
