using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TheatreERP.Application.Common.Interfaces;

namespace TheatreERP.Infrastructure.SignalR;

public sealed class RehearsalNotifier : IRehearsalNotifier
{
    private readonly ILogger<RehearsalNotifier> _logger;

    public RehearsalNotifier(ILogger<RehearsalNotifier> logger) => _logger = logger;

    public Task BroadcastStatusChangeAsync(Guid rehearsalId, string newStatus, string title, CancellationToken ct = default)
    {
        _logger.LogInformation("SignalR broadcast (stub) – RehearsalId={RehearsalId}, Status={Status}, Title={Title}",
            rehearsalId, newStatus, title);
        return Task.CompletedTask;
    }

    public Task SendToRehearsalGroupAsync(Guid rehearsalId, string newStatus, string title, CancellationToken ct = default)
    {
        _logger.LogInformation("SignalR group send (stub) – RehearsalId={RehearsalId}, Status={Status}, Title={Title}",
            rehearsalId, newStatus, title);
        return Task.CompletedTask;
    }
}
