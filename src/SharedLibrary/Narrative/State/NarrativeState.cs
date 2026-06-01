using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Narrative.State;

/// <summary>
/// BNOS — the full Narrative VM state at one point in time.
///
/// Emitted by <c>INarrativeVm.Run</c> — one snapshot per node executed.
/// Immutable; the VM produces a new instance per step rather than mutating in place.
/// </summary>
/// <param name="CurrentTimeSeconds">Wall-clock position on the story timeline.</param>
/// <param name="ActiveNodeIds">Nodes that began at this time slice (1+ for parallel slots).</param>
/// <param name="Energy">Aggregate energy scalars after this step.</param>
/// <param name="Characters">Per-character state at this slice. Keyed by <c>CharacterState.Id</c>.</param>
public sealed record NarrativeState(
    int CurrentTimeSeconds,
    IReadOnlyList<string> ActiveNodeIds,
    EnergyState Energy,
    IReadOnlyDictionary<string, CharacterState> Characters)
{
    /// <summary>The opening state of every VM run.</summary>
    public static NarrativeState Initial { get; } = new(
        CurrentTimeSeconds: 0,
        ActiveNodeIds: ImmutableArray<string>.Empty,
        Energy: EnergyState.Neutral,
        Characters: ImmutableDictionary<string, CharacterState>.Empty);
}
