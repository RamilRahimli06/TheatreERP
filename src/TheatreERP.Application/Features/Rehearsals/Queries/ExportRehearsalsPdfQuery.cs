using AutoMapper;
using MediatR;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Interfaces;

namespace TheatreERP.Application.Features.Rehearsals.Queries;

// ═════════════════════════════════════════════════════════════════════════════
// QUERY DEFINITION
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// CQRS Query that fetches rehearsals within an optional date window and
/// delegates PDF rendering to <see cref="IPdfService"/>.
///
/// Returned value is the raw PDF <c>byte[]</c> ready to be streamed
/// directly to the HTTP response as <c>application/pdf</c>.
///
/// <para>Design notes:</para>
/// <list type="bullet">
///   <item>The handler never imports QuestPDF – it only talks to <see cref="IPdfService"/>.</item>
///   <item>Both filter parameters are nullable; omitting them exports all rehearsals.</item>
///   <item>Results are ordered by <c>StartTime</c> ascending before PDF generation.</item>
/// </list>
/// </summary>
/// <param name="StartDate">
/// Optional inclusive lower bound (UTC).
/// When null, no lower bound is applied.
/// </param>
/// <param name="EndDate">
/// Optional inclusive upper bound (UTC).
/// When null, no upper bound is applied.
/// </param>
/// <param name="RepertoireId">
/// Optional filter by specific production.
/// </param>
/// <param name="RoomId">
/// Optional filter by rehearsal room.
/// </param>
public record ExportRehearsalsPdfQuery(
    DateTime?  StartDate    = null,
    DateTime?  EndDate      = null,
    Guid?      RepertoireId = null,
    Guid?      RoomId       = null
) : IRequest<byte[]>;

// ═════════════════════════════════════════════════════════════════════════════
// HANDLER
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Handles <see cref="ExportRehearsalsPdfQuery"/>:
/// <list type="number">
///   <item>Fetches rehearsals with full navigation data (Room, Repertoire, Conductor, Participants).</item>
///   <item>Applies optional date-range and entity filters.</item>
///   <item>Sorts results chronologically.</item>
///   <item>Delegates rendering to <see cref="IPdfService.GenerateRehearsalsSchedulePdf"/>.</item>
///   <item>Returns the raw PDF bytes – the controller streams them to the client.</item>
/// </list>
/// </summary>
public sealed class ExportRehearsalsPdfQueryHandler : IRequestHandler<ExportRehearsalsPdfQuery, byte[]>
{
    private readonly IUnitOfWork  _uow;
    private readonly IMapper      _mapper;
    private readonly IPdfService  _pdfService;

    public ExportRehearsalsPdfQueryHandler(
        IUnitOfWork  uow,
        IMapper      mapper,
        IPdfService  pdfService)
    {
        _uow        = uow;
        _mapper     = mapper;
        _pdfService = pdfService;
    }

    public async Task<byte[]> Handle(ExportRehearsalsPdfQuery query, CancellationToken ct)
    {
        // ── 1. Determine effective date window ────────────────────────────────
        var start = query.StartDate ?? DateTime.UtcNow.AddYears(-10);
        var end   = query.EndDate   ?? DateTime.UtcNow.AddYears(10);

        // ── 2. Fetch data via the specialised eager-loading repository method ─
        //      GetByDateRangeAsync includes Room, Repertoire, and Conductor.
        var entities = await _uow.Rehearsals.GetByDateRangeAsync(start, end, ct);

        // ── 3. Apply optional secondary filters ────────────────────────────────
        var filtered = entities.AsEnumerable();

        if (query.RepertoireId.HasValue)
            filtered = filtered.Where(r => r.RepertoireId == query.RepertoireId.Value);

        if (query.RoomId.HasValue)
            filtered = filtered.Where(r => r.RoomId == query.RoomId.Value);

        // ── 4. Eagerly load participant details for each rehearsal ─────────────
        //      We load them individually to keep the repository interface clean
        //      and avoid a Cartesian product in a single mega-query.
        var rehearsalList = filtered.OrderBy(r => r.StartTime).ToList();

        var fullRehearsals = new List<Domain.Entities.Rehearsal>(rehearsalList.Count);
        foreach (var r in rehearsalList)
        {
            // GetWithParticipantsAsync returns the fully-loaded aggregate.
            var full = await _uow.Rehearsals.GetWithParticipantsAsync(r.Id, ct);
            if (full is not null)
                fullRehearsals.Add(full);
        }

        // ── 5. Project to DTOs ─────────────────────────────────────────────────
        var dtos = _mapper.Map<IReadOnlyList<RehearsalDto>>(fullRehearsals);

        // ── 6. Build a human-readable subtitle for the PDF header ─────────────
        var subtitle = BuildSubtitle(query.StartDate, query.EndDate);

        // ── 7. Delegate rendering – no QuestPDF reference here ────────────────
        return _pdfService.GenerateRehearsalsSchedulePdf(
            rehearsals:  dtos,
            generatedAt: DateTime.UtcNow,
            subtitle:    subtitle);
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private static string? BuildSubtitle(DateTime? start, DateTime? end)
    {
        return (start, end) switch
        {
            (not null, not null) =>
                $"{start.Value:dd MMM yyyy} – {end.Value:dd MMM yyyy}",
            (not null, null) =>
                $"From {start.Value:dd MMM yyyy}",
            (null, not null) =>
                $"Up to {end.Value:dd MMM yyyy}",
            _ => null
        };
    }
}
