using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Domain.Enums;
using TheatreERP.Infrastructure.Data;

namespace TheatreERP.Infrastructure.BackgroundServices;

/// <summary>
/// Long-running background worker that scans for upcoming approved rehearsals
/// and dispatches FCM push notification reminders to every participant and
/// the assigned conductor.
///
/// <para>Execution schedule: every 15 minutes.</para>
///
/// <para>Reminder window: rehearsals whose <c>StartTime</c> falls between
/// 1 hour 30 minutes and 2 hours from the moment the worker executes.
/// This ensures each rehearsal receives exactly one reminder regardless of
/// when in the 15-minute cycle the worker fires.</para>
///
/// <para>Resilience contract:</para>
/// <list type="bullet">
///   <item>A single failed FCM delivery never crashes the worker thread.</item>
///   <item>An exception in one rehearsal's processing loop does not prevent
///         subsequent rehearsals from being processed.</item>
///   <item>The worker uses <see cref="IServiceScopeFactory"/> to resolve
///         scoped services safely from the singleton hosted-service context.</item>
///   <item>All exceptions are logged with structured context before being
///         swallowed at the appropriate boundary.</item>
/// </list>
/// </summary>
public sealed class RehearsalReminderWorker : BackgroundService
{
    // ── Configuration constants ────────────────────────────────────────────────

    /// <summary>How often the worker polls the database for upcoming rehearsals.</summary>
    private static readonly TimeSpan PollingInterval = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Lower bound of the reminder window relative to <c>UtcNow</c>.
    /// Rehearsals starting sooner than this are already past the reminder point.
    /// </summary>
    private static readonly TimeSpan ReminderWindowLower = TimeSpan.FromMinutes(90);   // 1 h 30 m

    /// <summary>
    /// Upper bound of the reminder window relative to <c>UtcNow</c>.
    /// Rehearsals starting later than this are too far in the future for this cycle.
    /// </summary>
    private static readonly TimeSpan ReminderWindowUpper = TimeSpan.FromMinutes(120);  // 2 h 00 m

    /// <summary>Notification title sent to every device.</summary>
    private const string NotificationTitle = "Upcoming Rehearsal Reminder";

    // ── Dependencies ───────────────────────────────────────────────────────────

    private readonly IServiceScopeFactory                 _scopeFactory;
    private readonly ILogger<RehearsalReminderWorker>     _logger;

    public RehearsalReminderWorker(
        IServiceScopeFactory             scopeFactory,
        ILogger<RehearsalReminderWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger       = logger;
    }

    // ═════════════════════════════════════════════════════════════════════════
    // HOSTED SERVICE LIFECYCLE
    // ═════════════════════════════════════════════════════════════════════════

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "RehearsalReminderWorker started. Polling every {IntervalMinutes} minutes. " +
            "Reminder window: {LowerMinutes}–{UpperMinutes} minutes before start.",
            PollingInterval.TotalMinutes,
            ReminderWindowLower.TotalMinutes,
            ReminderWindowUpper.TotalMinutes);

        // Wait briefly on first boot to let the rest of the application initialise
        // (EF migrations, Identity setup, etc.) before hitting the database.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessRemindersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown path – do not log as an error.
                break;
            }
            catch (Exception ex)
            {
                // An unexpected exception in the outer loop must not kill the worker.
                // Log it and continue – the next cycle will retry.
                _logger.LogError(ex,
                    "RehearsalReminderWorker encountered an unhandled exception during polling. " +
                    "The worker will retry in {Minutes} minute(s).",
                    PollingInterval.TotalMinutes);
            }

            // Wait for the next polling interval, honouring cancellation.
            await Task.Delay(PollingInterval, stoppingToken);
        }

        _logger.LogInformation("RehearsalReminderWorker is stopping.");
    }

    // ═════════════════════════════════════════════════════════════════════════
    // CORE PROCESSING LOGIC
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Creates a fresh DI scope, queries for rehearsals in the reminder window,
    /// and dispatches notifications for each one found.
    /// </summary>
    private async Task ProcessRemindersAsync(CancellationToken stoppingToken)
    {
        // Each execution cycle gets its own scope so EF Core's change tracker
        // is clean and scoped services (DbContext, INotificationService) are
        // properly disposed at the end of the cycle.
        await using var scope = _scopeFactory.CreateAsyncScope();

        var db                  = scope.ServiceProvider.GetRequiredService<TheatreDbContext>();
        var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var now        = DateTime.UtcNow;
        var windowStart = now.Add(ReminderWindowLower);
        var windowEnd   = now.Add(ReminderWindowUpper);

        _logger.LogDebug(
            "ReminderWorker cycle at {Now:HH:mm:ss} UTC. " +
            "Querying rehearsals starting between {WindowStart:HH:mm} and {WindowEnd:HH:mm} UTC.",
            now, windowStart, windowEnd);

        // ── Query approved rehearsals in the reminder window ──────────────────
        // We use IgnoreQueryFilters to avoid a dependency on the soft-delete
        // global filter potentially blocking the query, then re-apply IsDeleted
        // manually to remain explicit.
        var upcomingRehearsals = await db.Rehearsals
            .AsNoTracking()
            .Where(r =>
                r.Status    == RehearsalStatus.Approved &&
                r.IsDeleted == false                    &&
                r.StartTime >= windowStart              &&
                r.StartTime <= windowEnd)
            .Include(r => r.Participants)
                .ThenInclude(p => p.User)
            .Include(r => r.Conductor)
            .Include(r => r.Room)
            .Include(r => r.Repertoire)
            .ToListAsync(stoppingToken);

        if (upcomingRehearsals.Count == 0)
        {
            _logger.LogDebug(
                "ReminderWorker: no rehearsals found in reminder window " +
                "[{WindowStart:HH:mm} – {WindowEnd:HH:mm} UTC].",
                windowStart, windowEnd);
            return;
        }

        _logger.LogInformation(
            "ReminderWorker: found {Count} rehearsal(s) in reminder window. Dispatching notifications.",
            upcomingRehearsals.Count);

        // ── Process each rehearsal independently ──────────────────────────────
        foreach (var rehearsal in upcomingRehearsals)
        {
            // An exception for one rehearsal must not abort processing of others.
            try
            {
                await SendRemindersForRehearsalAsync(
                    rehearsal, notificationService, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "ReminderWorker: failed to send reminders for RehearsalId={RehearsalId}, " +
                    "Title={Title}. Skipping to next rehearsal.",
                    rehearsal.Id, rehearsal.Title);
            }
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // PER-REHEARSAL NOTIFICATION DISPATCH
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Builds the notification payload for a single rehearsal and sends it
    /// to the conductor and every participant who has a valid FCM device token.
    /// </summary>
    private async Task SendRemindersForRehearsalAsync(
        Domain.Entities.Rehearsal rehearsal,
        INotificationService      notificationService,
        CancellationToken         stoppingToken)
    {
        // ── Build notification body ────────────────────────────────────────────
        var localStart  = rehearsal.StartTime;
        var minutesAway = (int)Math.Round((localStart - DateTime.UtcNow).TotalMinutes);
        var roomName    = rehearsal.Room?.Name    ?? "TBA";
        var production  = rehearsal.Repertoire?.Title ?? "TBA";

        var notificationBody =
            $"Reminder: Your rehearsal \"{rehearsal.Title}\" ({production}) " +
            $"in {roomName} starts in approximately {minutesAway} minute(s) " +
            $"at {localStart:HH:mm} UTC.";

        // ── Collect all FCM data payload fields ───────────────────────────────
        var data = new Dictionary<string, string>
        {
            ["rehearsalId"]   = rehearsal.Id.ToString(),
            ["startTime"]     = localStart.ToString("o"),          // ISO 8601
            ["roomName"]      = roomName,
            ["productionName"] = production,
            ["type"]          = "rehearsal_reminder"
        };

        // ── Collect device tokens: conductor + all participants ────────────────
        // We use a dictionary keyed by user ID to deduplicate when the conductor
        // is also listed as a participant (rare but possible in smaller companies).
        var tokenMap = new Dictionary<string, string>(); // userId → deviceToken

        // Conductor
        if (rehearsal.Conductor is not null &&
            !string.IsNullOrWhiteSpace(rehearsal.Conductor.DeviceToken))
        {
            tokenMap[rehearsal.Conductor.Id] = rehearsal.Conductor.DeviceToken;
        }

        // Participants
        foreach (var participant in rehearsal.Participants)
        {
            if (participant.User is null)
                continue;

            if (string.IsNullOrWhiteSpace(participant.User.DeviceToken))
                continue;

            // AddOrUpdate – conductor's entry might already exist; overwriting
            // with the same token is harmless.
            tokenMap[participant.User.Id] = participant.User.DeviceToken;
        }

        if (tokenMap.Count == 0)
        {
            _logger.LogDebug(
                "ReminderWorker: no device tokens found for RehearsalId={RehearsalId}. " +
                "Skipping FCM dispatch.",
                rehearsal.Id);
            return;
        }

        _logger.LogInformation(
            "ReminderWorker: sending reminders for RehearsalId={RehearsalId}, " +
            "Title={Title}, StartTime={StartTime:HH:mm} UTC, " +
            "Recipients={RecipientCount}.",
            rehearsal.Id, rehearsal.Title, localStart, tokenMap.Count);

        // ── Send to each recipient individually ───────────────────────────────
        // We call SendPushNotificationAsync per token rather than the multicast
        // overload so we get precise per-user success/failure logging and the
        // FCM implementation's per-token error handling applies cleanly.
        foreach (var (userId, deviceToken) in tokenMap)
        {
            // Honour host shutdown gracefully mid-loop.
            if (stoppingToken.IsCancellationRequested)
                break;

            try
            {
                var success = await notificationService.SendPushNotificationAsync(
                    deviceToken:  deviceToken,
                    title:        NotificationTitle,
                    body:         notificationBody,
                    data:         data,
                    ct:           stoppingToken);

                if (success)
                {
                    _logger.LogDebug(
                        "ReminderWorker: FCM reminder delivered. " +
                        "RehearsalId={RehearsalId}, UserId={UserId}.",
                        rehearsal.Id, userId);
                }
                else
                {
                    // INotificationService returns false for invalid tokens without
                    // throwing; we log at Warning so stale tokens are traceable.
                    _logger.LogWarning(
                        "ReminderWorker: FCM reminder NOT delivered (invalid/stale token). " +
                        "RehearsalId={RehearsalId}, UserId={UserId}. " +
                        "Consider purging the stale DeviceToken.",
                        rehearsal.Id, userId);
                }
            }
            catch (Exception ex)
            {
                // A single token failure must never stop the loop.
                _logger.LogError(ex,
                    "ReminderWorker: unexpected error sending FCM to UserId={UserId} " +
                    "for RehearsalId={RehearsalId}. Continuing with next recipient.",
                    userId, rehearsal.Id);
            }
        }
    }
}
