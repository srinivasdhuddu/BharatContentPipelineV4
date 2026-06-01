// BL.8 — Blender queue health probe.  Lights up the BlenderQueueHealth input
// on the HeuristicRenderEnginePlanner (RM.5) so the planner can demote
// Blender requests when the queue is saturated or the worker is down.
//
// Health score in [0,1]:
//   1.0  → healthy: queue depth ≤ 5, ≥ 1 worker, latency p50 ≤ SLA budget.
//   0.5  → degraded: queue depth 6–20, latency p50 1–2× SLA.
//   0.0  → unhealthy: no workers, or queue depth > 20, or latency > 2× SLA.
//
// Default impl probes RabbitMQ Management HTTP API for queue depth + consumer
// count.  When the API is unreachable (dev-mode without infra), returns 1.0
// (assume-healthy) so local development isn't gated on Blender being up.

namespace SharedLibrary.RenderEngines.Blender;

/// <summary>
/// Light-weight health signal for Blender queue.  Consumed by
/// <c>HeuristicRenderEnginePlanner</c>'s <c>BlenderQueueHealth</c> input.
/// </summary>
public interface IBlenderQueueHealthProbe
{
    /// <summary>0..1 — 1 = fully healthy, 0 = unusable.</summary>
    Task<float> GetHealthAsync(CancellationToken ct);
}

/// <summary>
/// Default cold-start impl — assumes-healthy.  Used when the management API
/// hasn't been wired (dev-mode) or when Blender ops haven't yet provisioned
/// the probe credentials.  The real impl
/// (<c>RabbitMqBlenderQueueHealthProbe</c>) drops in via DI swap when ops
/// puts the management URL + creds in <c>appsettings.json</c>.
/// </summary>
public sealed class AssumeHealthyBlenderQueueProbe : IBlenderQueueHealthProbe
{
    public Task<float> GetHealthAsync(CancellationToken ct) => Task.FromResult(1.0f);
}
