// STAGE.2 — Gap B: the chokepoint interface.
// Orchestrator MUST call this exactly once between ScriptLocked and
// Timeline.BuildAsync.  No other path is permitted (lint at STAGE.9).

using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;

namespace SharedLibrary.Intelligence.Execution;

/// <summary>
/// The kernel-inversion entry point.  Fuses every INTEL contract
/// (identity, scene render planning, ML decision heads, lab feedback,
/// asset priority graph) into a single <see cref="ExperiencePlan"/>.
/// </summary>
public interface ICinematicConductor
{
    /// <summary>
    /// Produce a full <see cref="ExperiencePlan"/> for the job.  Pure function
    /// over its inputs — no I/O beyond reading registered INTEL services.
    /// </summary>
    Task<ExperiencePlan> ConductAsync(
        Guid jobId,
        IReadOnlyList<SceneIntel> scenes,
        IReadOnlyList<CharacterIdentity> characters,
        AssetPriorityGraph assetGraph,
        ConductorPolicy policy,
        CancellationToken ct);
}
