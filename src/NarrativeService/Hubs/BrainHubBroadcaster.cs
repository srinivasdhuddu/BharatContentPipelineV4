using Microsoft.AspNetCore.SignalR;

namespace NarrativeService.Hubs;

/// <summary>
/// BNOS Commit 9c — Producer-side facade for pushing brain events through
/// <see cref="BrainHub"/>.
///
/// Consumers (Orchestrator pipeline, self-correction loop, scoring callbacks)
/// inject <see cref="IBrainHubBroadcaster"/> and call <see cref="PublishAsync"/>.
/// The implementation forwards to the SignalR HubContext.
///
/// Validation gates (every call):
///   - jobId non-empty
///   - kind ∈ <see cref="BrainEventKinds.AllKinds"/> (unknown kinds are rejected
///     so the IDE never receives undocumented event types)
///   - sequence ≥ 0
/// </summary>
public interface IBrainHubBroadcaster
{
    Task PublishAsync(BrainEvent evt, CancellationToken ct = default);
}

/// <summary>SignalR-backed broadcaster — production wiring.</summary>
public sealed class SignalRBrainHubBroadcaster : IBrainHubBroadcaster
{
    private readonly IHubContext<BrainHub> _hub;

    public SignalRBrainHubBroadcaster(IHubContext<BrainHub> hub)
    {
        _hub = hub ?? throw new ArgumentNullException(nameof(hub));
    }

    public Task PublishAsync(BrainEvent evt, CancellationToken ct = default)
    {
        if (evt is null) throw new ArgumentNullException(nameof(evt));
        if (string.IsNullOrWhiteSpace(evt.JobId))
            throw new ArgumentException("JobId is required.", nameof(evt));
        if (string.IsNullOrWhiteSpace(evt.Kind))
            throw new ArgumentException("Kind is required.", nameof(evt));
        if (!BrainEventKinds.AllKinds.Contains(evt.Kind))
            throw new ArgumentException(
                $"Unknown brain event kind '{evt.Kind}'. Allowed: {string.Join(", ", BrainEventKinds.AllKinds)}",
                nameof(evt));
        if (evt.Sequence < 0)
            throw new ArgumentOutOfRangeException(nameof(evt), evt.Sequence, "Sequence must be non-negative.");

        return _hub.Clients
            .Group(BrainHub.JobGroupName(evt.JobId))
            .SendAsync(BrainHub.BrainEventMethod, evt, ct);
    }
}
