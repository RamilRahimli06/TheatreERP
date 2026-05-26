using Microsoft.Extensions.Logging;
using TheatreERP.Application.Common.Interfaces;

namespace TheatreERP.Infrastructure.Notifications;

/// <summary>
/// A no-op implementation of <see cref="INotificationService"/> that safely handles
/// scenarios where Firebase or another push notification service is not configured.
/// All methods complete successfully without sending any notifications.
/// </summary>
public sealed class NullNotificationService : INotificationService
{
    private readonly ILogger<NullNotificationService> _logger;

    public NullNotificationService(ILogger<NullNotificationService> logger)
        => _logger = logger;

    /// <summary>
    /// No-op: logs the request and returns true (success).
    /// </summary>
    public Task<bool> SendPushNotificationAsync(
        string deviceToken,
        string title,
        string body,
        IDictionary<string, string>? data = null,
        CancellationToken ct = default)
    {
        _logger.LogDebug(
            "NullNotificationService: Push notification skipped (no-op) – " +
            "DeviceToken={Token}, Title={Title}",
            deviceToken, title);

        return Task.FromResult(true);
    }

    /// <summary>
    /// No-op: logs the request and returns immediately.
    /// </summary>
    public Task SendMulticastAsync(
        IEnumerable<string> deviceTokens,
        string title,
        string body,
        IDictionary<string, string>? data = null,
        CancellationToken ct = default)
    {
        var count = deviceTokens?.Count() ?? 0;
        _logger.LogDebug(
            "NullNotificationService: Multicast notification skipped (no-op) – " +
            "Recipients={Count}, Title={Title}",
            count, title);

        return Task.CompletedTask;
    }
}
