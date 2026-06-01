using Microsoft.AspNetCore.SignalR;

namespace NarrativeService.Hubs;

/// <summary>
/// BNOS Commit 9c — SignalR hub serving the Cinematic IDE Whisper rail
/// + BNOS Lens panel.
///
/// One SignalR group per narrative job id. Clients call
/// <see cref="JoinJob(string)"/> with their target jobId and start receiving
/// <see cref="BrainEvent"/>s scoped to that job.
///
/// The hub does NOT generate, mutate, or persist events. It is a relay.
/// Producers (Orchestrator pipeline, self-correction loop, scoring complete
/// callbacks) push events via <see cref="IBrainHubBroadcaster"/>.
///
/// Map: app.MapHub&lt;BrainHub&gt;("/hubs/brain").
///
/// ADR notes:
///   - ADR-0010 (single-writer): hub does NOT write intel.* tables — those
///     writes still funnel through IntelligenceService HTTP endpoints.
///   - ADR-0012 (chokepoint): hub does NOT call ICinematicConductor — it is
///     a downstream observer of conductor outputs only.
///   - §I-2 (determinism): hub adds no timestamps; producers stamp Sequence.
/// </summary>
public sealed class BrainHub : Hub
{
    /// <summary>Group prefix; full group name = <c>"job:" + jobId</c>.</summary>
    public const string JobGroupPrefix = "job:";

    /// <summary>Method name on the client side that receives <see cref="BrainEvent"/>.</summary>
    public const string BrainEventMethod = "BrainEvent";

    /// <summary>Subscribe the calling connection to a specific job's brain stream.</summary>
    public Task JoinJob(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId))
            throw new HubException("jobId is required.");

        return Groups.AddToGroupAsync(Context.ConnectionId, JobGroupName(jobId));
    }

    /// <summary>Unsubscribe the calling connection from a job's brain stream.</summary>
    public Task LeaveJob(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId))
            throw new HubException("jobId is required.");

        return Groups.RemoveFromGroupAsync(Context.ConnectionId, JobGroupName(jobId));
    }

    /// <summary>Canonical group name for a jobId. Public for test access.</summary>
    public static string JobGroupName(string jobId) => JobGroupPrefix + jobId;
}
