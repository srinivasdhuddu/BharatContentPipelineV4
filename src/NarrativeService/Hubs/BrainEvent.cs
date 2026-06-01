namespace NarrativeService.Hubs;

/// <summary>
/// BNOS Commit 9c — Brain Event DTOs.
///
/// Wire shape for events streamed from NarrativeService → Cinematic IDE
/// (Whisper rail + BNOS Lens panel) over SignalR.
///
/// Determinism rule (§I-2): callers MUST stamp a stable, monotonically
/// increasing sequence number per (jobId, kind) tuple. The hub does not
/// add timestamps, randomness, or merge events — it relays only.
/// </summary>
public static class BrainEventKinds
{
    /// <summary>A measured-artifact score row was appended (mirrors BNOS03).</summary>
    public const string ScoringCompleted = "scoring-completed";

    /// <summary>A self-correction mutation was applied (mirrors BNOS01).</summary>
    public const string MutationApplied = "mutation-applied";

    /// <summary>A pending operator action was raised (Action Lens row).</summary>
    public const string ActionPending = "action-pending";

    /// <summary>The composite BNOS Lens snapshot was rebuilt — full refresh.</summary>
    public const string LensSnapshot = "lens-snapshot";

    /// <summary>A short text whisper for the rail (e.g. "rerendering scene 3").</summary>
    public const string Whisper = "whisper";

    /// <summary>Locked roster — used by tests to assert no kinds are silently added/dropped.</summary>
    public static readonly IReadOnlyList<string> AllKinds = new[]
    {
        ScoringCompleted, MutationApplied, ActionPending, LensSnapshot, Whisper,
    };
}

/// <summary>
/// One brain event. Payload is opaque JSON to the hub — the IDE projects
/// it into typed Lens snapshots. Sequence is for client-side gap detection.
/// </summary>
/// <param name="JobId">Narrative job id this event belongs to (group key).</param>
/// <param name="Kind">One of <see cref="BrainEventKinds.AllKinds"/>.</param>
/// <param name="Sequence">Monotonic per-(jobId, kind) counter assigned by the producer.</param>
/// <param name="Payload">Opaque JSON-serialisable payload.</param>
public sealed record BrainEvent(
    string JobId,
    string Kind,
    long Sequence,
    object? Payload);
