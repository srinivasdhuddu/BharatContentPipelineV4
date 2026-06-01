using System.Collections.Generic;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Commit 14 — soft validator that fires when the simulated audience's
/// <see cref="AudienceState.CognitiveLoad"/> exceeds <see cref="OverloadCeiling"/>
/// after the activation gate.
/// </summary>
public sealed class CognitiveOverloadValidator : INarrativeValidator
{
    public const double DefaultOverloadCeiling = 0.80;
    public const int    DefaultAfterSeconds    = 300;

    private readonly IAudienceSimulator _sim;
    public double OverloadCeiling { get; }
    public int    AfterSeconds    { get; }

    public CognitiveOverloadValidator(
        IAudienceSimulator? simulator = null,
        double overloadCeiling = DefaultOverloadCeiling,
        int afterSeconds = DefaultAfterSeconds)
    {
        _sim = simulator ?? new DeterministicAudienceSimulator();
        OverloadCeiling = overloadCeiling;
        AfterSeconds = afterSeconds;
    }

    public string Label => ValidatorLabelMapper.LabelCognitiveOverload;
    public bool   HardFail => false;

    public string? Inspect(NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory, NarrativeState latest)
    {
        if (latest.CurrentTimeSeconds <= AfterSeconds) return null;
        var audience = AudienceTrajectory.Replay(_sim, graph, trajectory);
        if (audience.Count == 0) return null;
        var current = audience[^1];
        if (current.CognitiveLoad > OverloadCeiling)
        {
            return $"Cognitive overload at {latest.CurrentTimeSeconds}s: " +
                   $"load={current.CognitiveLoad:F3} above ceiling={OverloadCeiling:F2}.";
        }
        return null;
    }
}
