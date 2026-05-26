using Microsoft.Extensions.DependencyInjection;
using QuestPDF.Infrastructure;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Infrastructure.PDF;

namespace TheatreERP.Infrastructure.DependencyInjection;

/// <summary>
/// Registers QuestPDF and the <see cref="IPdfService"/> implementation.
///
/// <para>License note:</para>
/// QuestPDF 2024.x uses a community licence for non-commercial / open-source
/// projects.  Set <c>QuestPDF.Settings.License = LicenseType.Community</c>
/// <b>once</b> at application startup (done here so it is never forgotten).
/// For commercial deployments replace <c>LicenseType.Community</c> with
/// <c>LicenseType.Professional</c> or <c>LicenseType.Enterprise</c> and
/// supply your licence key via <c>QuestPDF.Settings.LicenseKey</c>.
/// </para>
/// </summary>
public static class PdfServiceRegistration
{
    /// <summary>
    /// Configures the QuestPDF global licence and registers
    /// <see cref="RehearsalSchedulePdfService"/> as the
    /// <see cref="IPdfService"/> singleton.
    ///
    /// PDF generation is stateless and thread-safe, so Singleton is the
    /// correct lifetime here – it avoids reconstructing the service for
    /// every request.
    /// </summary>
    public static IServiceCollection AddPdfServices(this IServiceCollection services)
    {
        // ── QuestPDF global licence configuration ─────────────────────────────
        // Must be called before any Document.Create() invocation.
        QuestPDF.Settings.License = LicenseType.Community;

        // ── Service registration ──────────────────────────────────────────────
        services.AddSingleton<IPdfService, RehearsalSchedulePdfService>();

        return services;
    }
}
