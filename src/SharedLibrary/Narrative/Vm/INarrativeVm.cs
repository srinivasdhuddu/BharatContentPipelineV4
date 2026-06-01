using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>BNOS — outcome of one VM run.</summary>
/// <param name="Trajectory">One <see cref="NarrativeState"/> per <see cref="ExecutionSlot"/> executed.</param>
/// <param name="Schedule">The slots produced by the scheduler.</param>
/// <param name="Warnings">Soft validator messages collected without failing the run.</param>
public sealed record NarrativeRunResult(
    IReadOnlyList<NarrativeState> Trajectory,
    IReadOnlyList<ExecutionSlot> Schedule,
    IReadOnlyList<string> Warnings);

/// <summary>BNOS Layer 2 — runs an Executable Narrative Graph deterministically.</summary>
public interface INarrativeVm
{
    /// <summary>
    /// Executes the graph end-to-end and returns the full trajectory + schedule.
    /// Pure function: same inputs ⇒ byte-identical outputs.
    /// </summary>
    /// <param name="graph">The ENG to execute.</param>
    /// <param name="validators">Optional list of validators consulted after every slot.</param>
    /// <exception cref="NarrativeVmException">Thrown when a hard-fail validator fires.</exception>
    NarrativeRunResult Run(NarrativeGraph graph, IReadOnlyList<INarrativeValidator>? validators = null);
}
