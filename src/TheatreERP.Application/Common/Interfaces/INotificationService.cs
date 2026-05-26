namespace TheatreERP.Application.Common.Interfaces;

// ═════════════════════════════════════════════════════════════════════════════
// PUSH NOTIFICATION ABSTRACTION
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Abstraction for sending push notifications to mobile / web clients.
/// The Application layer depends only on this interface; the concrete
/// Firebase implementation lives in Infrastructure and is injected at runtime.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Sends a push notification to a single device.
    /// Returns <c>false</c> (and logs) when the token is invalid or the
    /// delivery fails, so the caller never needs to handle FCM exceptions.
    /// </summary>
    /// <param name="deviceToken">FCM registration token for the target device.</param>
    /// <param name="title">Notification title visible in the system tray.</param>
    /// <param name="body">Notification body text.</param>
    /// <param name="data">Optional key/value data payload for silent processing.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<bool> SendPushNotificationAsync(
        string                       deviceToken,
        string                       title,
        string                       body,
        IDictionary<string, string>? data = null,
        CancellationToken            ct   = default);

    /// <summary>
    /// Sends the same notification to multiple devices in parallel.
    /// Invalid tokens are silently skipped; the method never throws.
    /// </summary>
    /// <param name="deviceTokens">Collection of FCM registration tokens.</param>
    /// <param name="title">Notification title.</param>
    /// <param name="body">Notification body.</param>
    /// <param name="data">Optional data payload.</param>
    /// <param name="ct">Cancellation token.</param>
    Task SendMulticastAsync(
        IEnumerable<string>          deviceTokens,
        string                       title,
        string                       body,
        IDictionary<string, string>? data = null,
        CancellationToken            ct   = default);
}

// ═════════════════════════════════════════════════════════════════════════════
// SIGNALR HUB ABSTRACTION  (Application layer knows the shape, not the hub)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Strongly-typed client contract for the <c>RehearsalHub</c>.
/// Keeps the Application layer decoupled from SignalR by depending on this
/// interface rather than <c>IHubContext&lt;RehearsalHub&gt;</c>.
/// </summary>
public interface IRehearsalNotifier
{
    /// <summary>
    /// Broadcasts a rehearsal status change to all connected SignalR clients.
    /// </summary>
    Task BroadcastStatusChangeAsync(
        Guid   rehearsalId,
        string newStatus,
        string title,
        CancellationToken ct = default);

    /// <summary>
    /// Sends a rehearsal update to the specific group identified by <paramref name="rehearsalId"/>.
    /// Only clients who have joined that rehearsal's group receive the message.
    /// </summary>
    Task SendToRehearsalGroupAsync(
        Guid   rehearsalId,
        string newStatus,
        string title,
        CancellationToken ct = default);
}
