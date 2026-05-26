using TheatreERP.Application.DTOs;

namespace TheatreERP.Application.Common.Interfaces;

/// <summary>
/// Contract for PDF generation services.
/// Defined in the Application layer so the CQRS handler can depend on the
/// abstraction without any reference to QuestPDF or other rendering libraries.
/// The concrete implementation lives in Infrastructure and is injected at runtime.
/// </summary>
public interface IPdfService
{
    /// <summary>
    /// Generates a professional, tabular rehearsal-schedule PDF document.
    /// </summary>
    /// <param name="rehearsals">
    /// Fully hydrated rehearsal DTOs that include Room, Repertoire,
    /// Conductor, and Participants data.
    /// </param>
    /// <param name="generatedAt">
    /// The UTC timestamp to print in the document header.
    /// Pass <c>DateTime.UtcNow</c> from the handler for testability.
    /// </param>
    /// <param name="reportTitle">
    /// Optional override for the report heading.
    /// Defaults to "Opera and Ballet Theater – Rehearsal Schedule".
    /// </param>
    /// <param name="subtitle">
    /// Optional date-range subtitle shown below the main heading,
    /// e.g. "01 Jan 2025 – 31 Jan 2025".
    /// </param>
    /// <returns>The raw PDF binary content as a byte array.</returns>
    byte[] GenerateRehearsalsSchedulePdf(
        IReadOnlyList<RehearsalDto> rehearsals,
        DateTime                    generatedAt,
        string?                     reportTitle = null,
        string?                     subtitle    = null);
}
