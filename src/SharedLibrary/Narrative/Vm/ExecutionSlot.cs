using System.Collections.Generic;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS — one slot in the Narrative Scheduler's output.
/// A slot starts at <see cref="StartTimeSeconds"/>, has a fixed duration,
/// and contains 1+ node ids. More than one id ⇒ those nodes run in parallel
/// (they had no hard dependency between them and shared a start time).
/// </summary>
/// <param name="StartTimeSeconds">Earliest start time when all hard dependencies are satisfied.</param>
/// <param name="DurationSeconds">Slot duration. For parallel slots = max of contained nodes.</param>
/// <param name="NodeIds">Nodes scheduled in this slot, deterministically sorted by id.</param>
public sealed record ExecutionSlot(
    int StartTimeSeconds,
    int DurationSeconds,
    IReadOnlyList<string> NodeIds);
