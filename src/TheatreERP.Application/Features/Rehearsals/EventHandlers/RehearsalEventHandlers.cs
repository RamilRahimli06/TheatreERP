using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using TheatreERP.Application.Common.Events;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Domain.Entities;

namespace TheatreERP.Application.Features.Rehearsals.EventHandlers;

// ═════════════════════════════════════════════════════════════════════════════
// REHEARSAL APPROVED  – SignalR broadcast  +  FCM push
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Reacts to <see cref="RehearsalApprovedEvent"/> by:
/// 1. Broadcasting the status change to all connected SignalR clients in the
///    rehearsal's group.
/// 2. Sending an FCM push notification to the conductor and every participant
///    who has a registered device token.
///
/// This handler is intentionally decoupled from the command handler – if either
/// the SignalR call or the FCM call fails, the rehearsal is still approved in
/// the database and the failure is only logged.
/// </summary>
public sealed class RehearsalApprovedEventHandler
    : INotificationHandler<RehearsalApprovedEvent>
{
    private readonly IRehearsalNotifier              _signalR;
    private readonly INotificationService            _fcm;
    private readonly UserManager<AppUser>            _userManager;
    private readonly ILogger<RehearsalApprovedEventHandler> _logger;

    public RehearsalApprovedEventHandler(
        IRehearsalNotifier              signalR,
        INotificationService            fcm,
        UserManager<AppUser>            userManager,
        ILogger<RehearsalApprovedEventHandler> logger)
    {
        _signalR     = signalR;
        _fcm         = fcm;
        _userManager = userManager;
        _logger      = logger;
    }

    public async Task Handle(RehearsalApprovedEvent notification, CancellationToken ct)
    {
        // ── 1. Real-time SignalR push (group + broadcast) ──────────────────────
        await _signalR.SendToRehearsalGroupAsync(
            notification.RehearsalId,
            "Approved",
            notification.Title,
            ct);

        // ── 2. Collect device tokens for conductor + participants ──────────────
        var allUserIds = notification.ParticipantUserIds
            .Append(notification.ConductorId)
            .Distinct()
            .ToList();

        var deviceTokens = await CollectDeviceTokensAsync(allUserIds);

        if (deviceTokens.Count == 0)
        {
            _logger.LogDebug(
                "RehearsalApproved FCM skipped – no registered device tokens. " +
                "RehearsalId={RehearsalId}", notification.RehearsalId);
            return;
        }

        // ── 3. FCM multicast ───────────────────────────────────────────────────
        var title = "Rehearsal Approved";
        var body  = $"Your rehearsal \"{notification.Title}\" on " +
                    $"{notification.StartTime:dd MMM yyyy HH:mm} UTC has been approved.";

        var data = new Dictionary<string, string>
        {
            ["rehearsalId"] = notification.RehearsalId.ToString(),
            ["status"]      = "Approved",
            ["type"]        = "rehearsal_status_change"
        };

        await _fcm.SendMulticastAsync(deviceTokens, title, body, data, ct);

        _logger.LogInformation(
            "FCM multicast dispatched for RehearsalApproved – " +
            "RehearsalId={RehearsalId}, Recipients={Count}",
            notification.RehearsalId, deviceTokens.Count);
    }

    private async Task<List<string>> CollectDeviceTokensAsync(IEnumerable<string> userIds)
    {
        var tokens = new List<string>();

        foreach (var userId in userIds)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(userId);
                if (!string.IsNullOrWhiteSpace(user?.DeviceToken))
                    tokens.Add(user.DeviceToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Could not retrieve device token for UserId={UserId}", userId);
            }
        }

        return tokens;
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// REHEARSAL REJECTED  – SignalR  +  FCM
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Reacts to <see cref="RehearsalRejectedEvent"/> with the same SignalR +
/// FCM pattern, using a rejection-specific message body.
/// </summary>
public sealed class RehearsalRejectedEventHandler
    : INotificationHandler<RehearsalRejectedEvent>
{
    private readonly IRehearsalNotifier              _signalR;
    private readonly INotificationService            _fcm;
    private readonly UserManager<AppUser>            _userManager;
    private readonly ILogger<RehearsalRejectedEventHandler> _logger;

    public RehearsalRejectedEventHandler(
        IRehearsalNotifier              signalR,
        INotificationService            fcm,
        UserManager<AppUser>            userManager,
        ILogger<RehearsalRejectedEventHandler> logger)
    {
        _signalR     = signalR;
        _fcm         = fcm;
        _userManager = userManager;
        _logger      = logger;
    }

    public async Task Handle(RehearsalRejectedEvent notification, CancellationToken ct)
    {
        await _signalR.SendToRehearsalGroupAsync(
            notification.RehearsalId,
            "Rejected",
            notification.Title,
            ct);

        var allUserIds = notification.ParticipantUserIds
            .Append(notification.ConductorId)
            .Distinct()
            .ToList();

        var deviceTokens = await CollectDeviceTokensAsync(allUserIds);
        if (deviceTokens.Count == 0) return;

        var title = "Rehearsal Rejected";
        var body  = $"Your rehearsal \"{notification.Title}\" on " +
                    $"{notification.StartTime:dd MMM yyyy HH:mm} UTC was not approved. " +
                    $"Reason: {notification.RejectionReason}";

        var data = new Dictionary<string, string>
        {
            ["rehearsalId"] = notification.RehearsalId.ToString(),
            ["status"]      = "Rejected",
            ["type"]        = "rehearsal_status_change"
        };

        await _fcm.SendMulticastAsync(deviceTokens, title, body, data, ct);
    }

    private async Task<List<string>> CollectDeviceTokensAsync(IEnumerable<string> userIds)
    {
        var tokens = new List<string>();
        foreach (var uid in userIds)
        {
            var user = await _userManager.FindByIdAsync(uid);
            if (!string.IsNullOrWhiteSpace(user?.DeviceToken))
                tokens.Add(user.DeviceToken);
        }
        return tokens;
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// REHEARSAL CANCELLED  – SignalR  +  FCM
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Reacts to <see cref="RehearsalCancelledEvent"/>.
/// </summary>
public sealed class RehearsalCancelledEventHandler
    : INotificationHandler<RehearsalCancelledEvent>
{
    private readonly IRehearsalNotifier              _signalR;
    private readonly INotificationService            _fcm;
    private readonly UserManager<AppUser>            _userManager;
    private readonly ILogger<RehearsalCancelledEventHandler> _logger;

    public RehearsalCancelledEventHandler(
        IRehearsalNotifier              signalR,
        INotificationService            fcm,
        UserManager<AppUser>            userManager,
        ILogger<RehearsalCancelledEventHandler> logger)
    {
        _signalR     = signalR;
        _fcm         = fcm;
        _userManager = userManager;
        _logger      = logger;
    }

    public async Task Handle(RehearsalCancelledEvent notification, CancellationToken ct)
    {
        await _signalR.SendToRehearsalGroupAsync(
            notification.RehearsalId,
            "Cancelled",
            notification.Title,
            ct);

        var allUserIds = notification.ParticipantUserIds
            .Append(notification.ConductorId)
            .Distinct()
            .ToList();

        var deviceTokens = await CollectDeviceTokensAsync(allUserIds);
        if (deviceTokens.Count == 0) return;

        var title = "Rehearsal Cancelled";
        var body  = $"The rehearsal \"{notification.Title}\" on " +
                    $"{notification.StartTime:dd MMM yyyy HH:mm} UTC has been cancelled. " +
                    $"Reason: {notification.CancellationReason}";

        var data = new Dictionary<string, string>
        {
            ["rehearsalId"] = notification.RehearsalId.ToString(),
            ["status"]      = "Cancelled",
            ["type"]        = "rehearsal_status_change"
        };

        await _fcm.SendMulticastAsync(deviceTokens, title, body, data, ct);

        _logger.LogInformation(
            "FCM multicast dispatched for RehearsalCancelled – RehearsalId={RehearsalId}",
            notification.RehearsalId);
    }

    private async Task<List<string>> CollectDeviceTokensAsync(IEnumerable<string> userIds)
    {
        var tokens = new List<string>();
        foreach (var uid in userIds)
        {
            var user = await _userManager.FindByIdAsync(uid);
            if (!string.IsNullOrWhiteSpace(user?.DeviceToken))
                tokens.Add(user.DeviceToken);
        }
        return tokens;
    }
}
