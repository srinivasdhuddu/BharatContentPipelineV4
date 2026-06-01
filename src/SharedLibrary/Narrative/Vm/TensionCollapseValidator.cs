using System.Collections.Generic;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS — canonical example validator from "Cinematic OS Development.docx" §6.
///
/// Hard-fails the VM run if Tension drops below a configured floor after the
/// story has crossed a configured time threshold. Catches "mid-story tension
/// collapse" — the failure mode the research document calls out by name.
/// </summary>
/// <remarks>
/// Default thresholds: <c>Tension &lt; 0.20</c> at <c>t &gt; 900s</c>.
/// These match the canonical example that appears across both research docs.
/// </remarks>
public sealed class TensionCollapseValidator : INarrativeValidator
{
    private readonly double _tensionFloor;
    private readonly int _afterSeconds;

    public TensionCollapseValidator(double tensionFloor = 0.20, int afterSeconds = 900)
    {
        _tensionFloor = tensionFloor;
        _afterSeconds = afterSeconds;
    }

    public string Label => "tension-collapse";

    public bool HardFail => true;

    public string? Inspect(NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory, NarrativeState latest)
    {
        if (latest.CurrentTimeSeconds <= _afterSeconds) return null;
        if (latest.Energy.Tension < _tensionFloor)
        {
            return $"Mid-story tension collapse at {latest.CurrentTimeSeconds}s " +
                   $"(Tension={latest.Energy.Tension:F3} < floor={_tensionFloor:F2}).";
        }
        return null;
    }
}
