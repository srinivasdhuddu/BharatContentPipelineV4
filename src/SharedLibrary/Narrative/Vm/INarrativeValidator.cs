using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>BNOS — a validator runs after every VM step and either passes silently, warns, or hard-fails the run.</summary>
public interface INarrativeValidator
{
    /// <summary>Stable label used for diagnostics &amp; mutator routing.</summary>
    string Label { get; }

    /// <summary>If true, a triggered failure throws <see cref="NarrativeVmException"/>; otherwise it appends a warning to the run result.</summary>
    bool HardFail { get; }

    /// <summary>
    /// Inspect the just-emitted state. Return <c>null</c> for pass, or a non-empty diagnostic for failure.
    /// </summary>
    /// <param name="graph">The graph being executed (read-only).</param>
    /// <param name="trajectory">All states emitted so far, including <paramref name="latest"/>.</param>
    /// <param name="latest">The just-produced state for the most recent execution slot.</param>
    string? Inspect(NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory, NarrativeState latest);
}
