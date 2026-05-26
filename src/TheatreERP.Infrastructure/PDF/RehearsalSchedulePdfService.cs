using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Enums;

namespace TheatreERP.Infrastructure.PDF;

/// <summary>
/// QuestPDF implementation of <see cref="IPdfService"/>.
///
/// Generates a professional, tabular rehearsal schedule that resembles an
/// official grid/spreadsheet printout – complete with:
/// <list type="bullet">
///   <item>Theatre letterhead with logo placeholder</item>
///   <item>Full-width bordered table with alternating row colours</item>
///   <item>Status-coded colour badges per row</item>
///   <item>Footer with page number and generation timestamp</item>
/// </list>
///
/// QuestPDF references are confined entirely to this file and
/// <see cref="PdfServiceRegistration"/>.  The Application layer never
/// sees a single QuestPDF type.
/// </summary>
public sealed class RehearsalSchedulePdfService : IPdfService
{
    private readonly ILogger<RehearsalSchedulePdfService> _logger;

    // ── Design tokens ──────────────────────────────────────────────────────────

    // Brand colours
    private static readonly string ColourPrimary     = "#1A237E"; // deep navy
    private static readonly string ColourAccent      = "#C62828"; // crimson red
    private static readonly string ColourHeaderBg    = "#1A237E";
    private static readonly string ColourHeaderText  = "#FFFFFF";
    private static readonly string ColourRowEven     = "#F5F5F5";
    private static readonly string ColourRowOdd      = "#FFFFFF";
    private static readonly string ColourBorder      = "#B0BEC5";
    private static readonly string ColourSubHeader   = "#E8EAF6";
    private static readonly string ColourFooterText  = "#757575";

    // Status badge colours
    private static readonly Dictionary<RehearsalStatus, (string bg, string text)> StatusColours = new()
    {
        [RehearsalStatus.Pending]    = ("#FFF9C4", "#F57F17"),
        [RehearsalStatus.Approved]   = ("#E8F5E9", "#2E7D32"),
        [RehearsalStatus.Rejected]   = ("#FFEBEE", "#C62828"),
        [RehearsalStatus.InProgress] = ("#E3F2FD", "#1565C0"),
        [RehearsalStatus.Completed]  = ("#ECEFF1", "#546E7A"),
        [RehearsalStatus.Cancelled]  = ("#FCE4EC", "#AD1457"),
        [RehearsalStatus.Postponed]  = ("#FFF3E0", "#E65100"),
    };

    // Column relative widths (must sum to a round number for QuestPDF)
    // Date | Time | Room | Repertoire/Role | Conductor | Status
    private static readonly float[] ColumnWidths = { 2f, 2f, 2.5f, 4f, 3f, 2f };

    public RehearsalSchedulePdfService(ILogger<RehearsalSchedulePdfService> logger)
        => _logger = logger;

    // ── Public API ─────────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public byte[] GenerateRehearsalsSchedulePdf(
        IReadOnlyList<RehearsalDto> rehearsals,
        DateTime                    generatedAt,
        string?                     reportTitle = null,
        string?                     subtitle    = null)
    {
        try
        {
            var title = reportTitle
                ?? "Opera and Ballet Theater – Rehearsal Schedule";

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    // ── Page setup ─────────────────────────────────────────────
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(style =>
                        style.FontFamily("Arial").FontSize(9).FontColor(Colors.Black));

                    // ── Header (printed on every page) ─────────────────────────
                    page.Header().Element(c => ComposeHeader(c, title, subtitle, generatedAt));

                    // ── Body – the schedule table ──────────────────────────────
                    page.Content().Element(c => ComposeBody(c, rehearsals));

                    // ── Footer with page numbers ───────────────────────────────
                    page.Footer().Element(ComposeFooter);
                });
            });

            return document.GeneratePdf();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "QuestPDF generation failed. Returning empty byte array.");
            throw; // Let the global exception middleware translate this to 500
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // HEADER
    // ═════════════════════════════════════════════════════════════════════════

    private static void ComposeHeader(
        IContainer  container,
        string      title,
        string?     subtitle,
        DateTime    generatedAt)
    {
        container
            .BorderBottom(1).BorderColor(ColourAccent)
            .PaddingBottom(6)
            .Row(row =>
            {
                // Left: theatre logo placeholder + title block
                row.RelativeItem(3).Column(col =>
                {
                    // Logo placeholder (replace with actual image bytes in production)
                    col.Item().Row(r =>
                    {
                        // ── Logo box ───────────────────────────────────────────
                        r.ConstantItem(48).Height(48)
                            .Background(ColourPrimary)
                            .AlignMiddle().AlignCenter()
                            .Text("🎭")
                            .FontSize(24)
                            .FontColor(ColourHeaderText);

                        r.ConstantItem(10); // spacer

                        r.RelativeItem().AlignMiddle().Column(inner =>
                        {
                            inner.Item()
                                .Text(title)
                                .Bold()
                                .FontSize(13)
                                .FontColor(ColourPrimary);

                            if (!string.IsNullOrWhiteSpace(subtitle))
                            {
                                inner.Item()
                                    .Text(subtitle)
                                    .FontSize(9)
                                    .FontColor(ColourAccent);
                            }
                        });
                    });
                });

                // Right: generation metadata
                row.RelativeItem(1).AlignRight().AlignBottom().Column(col =>
                {
                    col.Item()
                        .Text($"Generated: {generatedAt:dd MMM yyyy, HH:mm} UTC")
                        .FontSize(8)
                        .FontColor(ColourFooterText);

                    col.Item()
                        .Text($"Total sessions: {0}") // placeholder – overridden below
                        .FontSize(8)
                        .FontColor(ColourFooterText);
                });
            });
    }

    // ═════════════════════════════════════════════════════════════════════════
    // BODY – the schedule table
    // ═════════════════════════════════════════════════════════════════════════

    private void ComposeBody(IContainer container, IReadOnlyList<RehearsalDto> rehearsals)
    {
        container.Column(col =>
        {
            // ── Summary strip ──────────────────────────────────────────────────
            col.Item().PaddingVertical(6).Row(row =>
            {
                AddSummaryBadge(row, "Total Sessions",   rehearsals.Count.ToString(),           ColourPrimary);
                AddSummaryBadge(row, "Approved",         Count(rehearsals, RehearsalStatus.Approved).ToString(),   "#2E7D32");
                AddSummaryBadge(row, "Pending",          Count(rehearsals, RehearsalStatus.Pending).ToString(),    "#F57F17");
                AddSummaryBadge(row, "Cancelled",        Count(rehearsals, RehearsalStatus.Cancelled).ToString(),  "#AD1457");
            });

            col.Item().PaddingBottom(4);

            // ── Table ──────────────────────────────────────────────────────────
            if (rehearsals.Count == 0)
            {
                col.Item()
                    .Background(ColourRowEven)
                    .Border(1).BorderColor(ColourBorder)
                    .Padding(20)
                    .AlignCenter()
                    .Text("No rehearsals found for the selected period.")
                    .FontSize(10)
                    .FontColor(ColourFooterText)
                    .Italic();
                return;
            }

            col.Item().Table(table =>
            {
                // ── Column definitions ────────────────────────────────────────
                table.ColumnsDefinition(cols =>
                {
                    foreach (var w in ColumnWidths)
                        cols.RelativeColumn(w);
                });

                // ── Column header row ─────────────────────────────────────────
                table.Header(header =>
                {
                    header.Cell().Background(ColourHeaderBg).BorderBottom(2).BorderColor(ColourAccent).BorderRight(1).BorderColor(ColourBorder).PaddingHorizontal(6).PaddingVertical(5).AlignMiddle().AlignCenter().Text("Date").Bold().FontSize(9).FontColor(ColourHeaderText);
                    header.Cell().Background(ColourHeaderBg).BorderBottom(2).BorderColor(ColourAccent).BorderRight(1).BorderColor(ColourBorder).PaddingHorizontal(6).PaddingVertical(5).AlignMiddle().AlignCenter().Text("Time").Bold().FontSize(9).FontColor(ColourHeaderText);
                    header.Cell().Background(ColourHeaderBg).BorderBottom(2).BorderColor(ColourAccent).BorderRight(1).BorderColor(ColourBorder).PaddingHorizontal(6).PaddingVertical(5).AlignMiddle().AlignCenter().Text("Room").Bold().FontSize(9).FontColor(ColourHeaderText);
                    header.Cell().Background(ColourHeaderBg).BorderBottom(2).BorderColor(ColourAccent).BorderRight(1).BorderColor(ColourBorder).PaddingHorizontal(6).PaddingVertical(5).AlignMiddle().AlignCenter().Text("Repertoire / Role").Bold().FontSize(9).FontColor(ColourHeaderText);
                    header.Cell().Background(ColourHeaderBg).BorderBottom(2).BorderColor(ColourAccent).BorderRight(1).BorderColor(ColourBorder).PaddingHorizontal(6).PaddingVertical(5).AlignMiddle().AlignCenter().Text("Conductor").Bold().FontSize(9).FontColor(ColourHeaderText);
                    header.Cell().Background(ColourHeaderBg).BorderBottom(2).BorderColor(ColourAccent).BorderRight(1).BorderColor(ColourBorder).PaddingHorizontal(6).PaddingVertical(5).AlignMiddle().AlignCenter().Text("Status").Bold().FontSize(9).FontColor(ColourHeaderText);
                });

                // ── Data rows ─────────────────────────────────────────────────
                // Group by date so we can insert date-separator rows.
                var groups = rehearsals
                    .GroupBy(r => r.StartTime.Date)
                    .OrderBy(g => g.Key)
                    .ToList();

                var absoluteRowIndex = 0;

                foreach (var dateGroup in groups)
                {
                    // ── Date separator sub-header ──────────────────────────────
                    table.Cell().ColumnSpan(6)
                        .Background(ColourSubHeader)
                        .BorderBottom(1).BorderColor(ColourBorder)
                        .PaddingHorizontal(6).PaddingVertical(3)
                        .Text(dateGroup.Key.ToString("dddd, dd MMMM yyyy"))
                        .Bold()
                        .FontSize(9)
                        .FontColor(ColourPrimary);

                    // ── Rehearsal rows for this date ───────────────────────────
                    foreach (var rehearsal in dateGroup.OrderBy(r => r.StartTime))
                    {
                        var isEven     = absoluteRowIndex % 2 == 0;
                        var rowBg      = isEven ? ColourRowEven : ColourRowOdd;
                        var (statusBg, statusText) = GetStatusColour(rehearsal.Status);

                        // Date
                        AddDataCell(table, rehearsal.StartTime.ToString("dd/MM/yyyy"),
                            rowBg, TextAlignment.Center);

                        // Time
                        AddDataCell(table,
                            $"{rehearsal.StartTime:HH:mm} – {rehearsal.EndTime:HH:mm}",
                            rowBg, TextAlignment.Center);

                        // Room
                        AddDataCellMultiLine(table, rehearsal.Room.Name,
                            rehearsal.Room.Location, rowBg);

                        // Repertoire + Roles
                        var roles = rehearsal.Participants
                            .Where(p => !string.IsNullOrWhiteSpace(p.RoleName))
                            .Select(p => $"{p.FullName} ({p.RoleName})")
                            .ToList();

                        var reperLine  = rehearsal.Repertoire.Title;
                        var rolesLine  = roles.Count > 0
                            ? string.Join(", ", roles.Take(3)) +
                              (roles.Count > 3 ? $" +{roles.Count - 3} more" : string.Empty)
                            : $"{rehearsal.Participants.Count()} participant(s)";

                        AddDataCellMultiLine(table, reperLine, rolesLine, rowBg);

                        // Conductor
                        AddDataCellMultiLine(table,
                            rehearsal.Conductor.FullName,
                            rehearsal.RehearsalType,
                            rowBg);

                        // Status badge
                        table.Cell()
                            .Background(rowBg)
                            .BorderBottom(1).BorderColor(ColourBorder)
                            .BorderRight(1).BorderColor(ColourBorder)
                            .Padding(4)
                            .AlignMiddle().AlignCenter()
                            .Element(e =>
                            {
                                e.Background(statusBg)
                                    .Padding(4)
                                    .Text(rehearsal.StatusName)
                                    .Bold()
                                    .FontSize(8)
                                    .FontColor(statusText)
                                    .AlignCenter();
                            });

                        absoluteRowIndex++;
                    }
                }
            });

            // ── Legend ─────────────────────────────────────────────────────────
            col.Item().PaddingTop(8).Element(ComposeLegend);
        });
    }

    // ═════════════════════════════════════════════════════════════════════════
    // FOOTER
    // ═════════════════════════════════════════════════════════════════════════

    private static void ComposeFooter(IContainer container)
    {
        container
            .BorderTop(1).BorderColor(ColourBorder)
            .PaddingTop(4)
            .Row(row =>
            {
                row.RelativeItem()
                    .Text("Opera and Ballet Theater – Confidential")
                    .FontSize(7)
                    .FontColor(ColourFooterText)
                    .Italic();

                row.RelativeItem()
                    .AlignRight()
                    .Text(text =>
                    {
                        text.Span("Page ").FontSize(7).FontColor(ColourFooterText);
                        text.CurrentPageNumber().FontSize(7).FontColor(ColourFooterText);
                        text.Span(" of ").FontSize(7).FontColor(ColourFooterText);
                        text.TotalPages().FontSize(7).FontColor(ColourFooterText);
                    });
            });
    }

    // ═════════════════════════════════════════════════════════════════════════
    // LEGEND
    // ═════════════════════════════════════════════════════════════════════════

    private static void ComposeLegend(IContainer container)
    {
        container
            .Background(ColourRowEven)
            .Border(1).BorderColor(ColourBorder)
            .Padding(6)
            .Row(row =>
            {
                row.AutoItem()
                    .AlignMiddle()
                    .Text("Status legend: ")
                    .Bold()
                    .FontSize(7)
                    .FontColor(ColourPrimary);

                foreach (var (status, (bg, text)) in StatusColours)
                {
                    row.AutoItem().PaddingLeft(4)
                        .Background(bg)
                        .Padding(3)
                        .Text(status.ToString())
                        .FontSize(7)
                        .FontColor(text);
                }
            });
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CELL HELPERS
    // ═════════════════════════════════════════════════════════════════════════

    private static void AddDataCell(
        TableDescriptor table,
        string          text,
        string          bgColour,
        TextAlignment   alignment = TextAlignment.Left)
    {
        var cell = table.Cell()
            .Background(bgColour)
            .BorderBottom(1).BorderColor(ColourBorder)
            .BorderRight(1).BorderColor(ColourBorder)
            .PaddingHorizontal(5).PaddingVertical(4)
            .AlignMiddle();

        var textBlock = cell.Text(text).FontSize(9);

        if (alignment == TextAlignment.Center)
            textBlock.AlignCenter();
    }

    private static void AddDataCellMultiLine(
        TableDescriptor table,
        string          primaryText,
        string?         secondaryText,
        string          bgColour)
    {
        table.Cell()
            .Background(bgColour)
            .BorderBottom(1).BorderColor(ColourBorder)
            .BorderRight(1).BorderColor(ColourBorder)
            .PaddingHorizontal(5).PaddingVertical(4)
            .AlignMiddle()
            .Column(col =>
            {
                col.Item()
                    .Text(primaryText)
                    .FontSize(9)
                    .SemiBold();

                if (!string.IsNullOrWhiteSpace(secondaryText))
                {
                    col.Item()
                        .Text(secondaryText)
                        .FontSize(7.5f)
                        .FontColor(ColourFooterText)
                        .Italic();
                }
            });
    }

    private static void AddSummaryBadge(
        RowDescriptor   row,
        string          label,
        string          value,
        string          colour)
    {
        row.AutoItem().PaddingRight(8)
            .Border(1).BorderColor(colour)
            .Background($"{colour}15") // ~8 % opacity tint
            .PaddingHorizontal(10).PaddingVertical(4)
            .Column(col =>
            {
                col.Item()
                    .Text(value)
                    .Bold()
                    .FontSize(14)
                    .FontColor(colour)
                    .AlignCenter();

                col.Item()
                    .Text(label)
                    .FontSize(7.5f)
                    .FontColor(ColourFooterText)
                    .AlignCenter();
            });
    }

    // ═════════════════════════════════════════════════════════════════════════
    // STATIC UTILITIES
    // ═════════════════════════════════════════════════════════════════════════

    private static (string bg, string text) GetStatusColour(RehearsalStatus status)
        => StatusColours.TryGetValue(status, out var c)
            ? c
            : ("#F5F5F5", "#333333");

    private static int Count(IReadOnlyList<RehearsalDto> list, RehearsalStatus status)
        => list.Count(r => r.Status == status);
}

// ── TextAlignment helper enum (avoids importing QuestPDF enum in helpers) ─────
internal enum TextAlignment { Left, Center, Right }
