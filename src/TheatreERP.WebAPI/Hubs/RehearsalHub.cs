using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace TheatreERP.WebAPI.Hubs;

// ═════════════════════════════════════════════════════════════════════════════
// STRONGLY-TYPED CLIENT CONTRACT
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Strongly-typed interface for messages the server pushes to every connected
/// client. Methods map directly to JavaScript / Dart / Swift event handlers.
/// </summary>
public interface IRehearsalClient
{
    /// <summary>
    /// Notifies the client that a rehearsal's status has changed.
    /// </summary>
    /// <param name="rehearsalId">The affected rehearsal's ID.</param>
    /// <param name="newStatus">String representation of the new status enum value.</param>
    /// <param name="title">Rehearsal title for display in notifications.</param>
    /// <param name="occurredAt">UTC timestamp of the change.</param>
    Task ReceiveRehearsalUpdate(
        Guid     rehearsalId,
        string   newStatus,
        string   title,
        DateTime occurredAt);

    /// <summary>
    /// Delivers a general-purpose notification message to the client.
    /// </summary>
    /// <param name="message">Human-readable message body.</param>
    /// <param name="severity">One of: "info", "success", "warning", "error".</param>
    Task ReceiveNotification(string message, string severity);

    /// <summary>
    /// Echoes back to the caller that they successfully joined a rehearsal group.
    /// </summary>
    /// <param name="rehearsalId">The group they joined.</param>
    Task JoinedRehearsalGroup(Guid rehearsalId);
}

// ═════════════════════════════════════════════════════════════════════════════
// REHEARSAL HUB
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// SignalR hub that pushes real-time rehearsal lifecycle events to clients.
///
/// Connection endpoint: <c>/hubs/rehearsal</c>
///
/// JWT authentication: The client must pass the access token either in the
/// standard <c>Authorization: Bearer …</c> header  OR  as a query-string
/// parameter named <c>access_token</c> (required for WebSocket and SSE
/// transports that cannot set headers).
///
/// Groups: Each rehearsal has its own group keyed by its GUID.
/// Clients should call <c>JoinRehearsalGroup</c> on connect so they only
/// receive events relevant to rehearsals they are involved in.
/// </summary>
[Authorize]
public sealed class RehearsalHub : Hub<IRehearsalClient>
{
    private readonly ILogger<RehearsalHub> _logger;

    public RehearsalHub(ILogger<RehearsalHub> logger) => _logger = logger;

    // ── Lifecycle callbacks ────────────────────────────────────────────────────

    /// <inheritdoc/>
    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        _logger.LogInformation(
            "SignalR client connected – ConnectionId={ConnectionId}, UserId={UserId}",
            Context.ConnectionId, userId);

        await base.OnConnectedAsync();
    }

    /// <inheritdoc/>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation(
            "SignalR client disconnected – ConnectionId={ConnectionId}, Reason={Reason}",
            Context.ConnectionId,
            exception?.Message ?? "clean disconnect");

        await base.OnDisconnectedAsync(exception);
    }

    // ── Client-callable hub methods ────────────────────────────────────────────

    /// <summary>
    /// Adds the caller to the SignalR group for a specific rehearsal so they
    /// receive targeted push messages for that rehearsal only.
    /// </summary>
    /// <param name="rehearsalId">Rehearsal to subscribe to.</param>
    public async Task JoinRehearsalGroup(Guid rehearsalId)
    {
        var groupName = GetRehearsalGroupName(rehearsalId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

        _logger.LogDebug(
            "ConnectionId={ConnectionId} joined group {Group}",
            Context.ConnectionId, groupName);

        // Acknowledge to the caller
        await Clients.Caller.JoinedRehearsalGroup(rehearsalId);
    }

    /// <summary>
    /// Removes the caller from the SignalR group for a specific rehearsal.
    /// </summary>
    /// <param name="rehearsalId">Rehearsal to unsubscribe from.</param>
    public async Task LeaveRehearsalGroup(Guid rehearsalId)
    {
        var groupName = GetRehearsalGroupName(rehearsalId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);

        _logger.LogDebug(
            "ConnectionId={ConnectionId} left group {Group}",
            Context.ConnectionId, groupName);
    }

    // ── Static helpers ─────────────────────────────────────────────────────────

    /// <summary>Returns the canonical SignalR group name for a rehearsal.</summary>
    public static string GetRehearsalGroupName(Guid rehearsalId)
        => $"rehearsal:{rehearsalId}";
}
