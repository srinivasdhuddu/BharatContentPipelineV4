using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Vm;

/// <summary>BNOS — produces the deterministic execution-slot schedule for a graph.</summary>
public interface INarrativeScheduler
{
    /// <summary>
    /// Produces the ordered slot list. Slot 0 starts at <c>t=0</c>; each subsequent slot
    /// starts at <c>max(EndTime of all hard predecessors)</c>. Soft dependencies are
    /// honoured when they don't force re-ordering of earlier slots.
    /// </summary>
    /// <exception cref="NarrativeVmException">Thrown when the graph cannot be scheduled (e.g. unsatisfiable constraints).</exception>
    IReadOnlyList<ExecutionSlot> Schedule(NarrativeGraph graph);
}
