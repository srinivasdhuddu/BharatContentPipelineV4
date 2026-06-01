using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Commit 14 — soft validator that fires when the simulated audience's
/// <see cref="AudienceState.Engagement"/> drops below <see cref="EngagementFloor"/>
/// after the activation gate.
///
/// <para>
/// Pure: derives the audience trajectory deterministically from the supplied
/// VM trajectory by replaying the active nodes through an
/// <see cref="IAudienceSimulator"/>. No clock, no random.
/// </para>
/// </summary>
public sealed class AudienceDisengagementValidator : INarrativeValidator
{
    public const double DefaultEngagementFloor = 0.35;
    public const int    DefaultAfterSeconds    = 600;

    private readonly IAudienceSimulator _sim;
    public double EngagementFloor { get; }
    public int    AfterSeconds    { get; }

    public AudienceDisengagementValidator(
        IAudienceSimulator? simulator = null,
        double engagementFloor = DefaultEngagementFloor,
        int afterSeconds = DefaultAfterSeconds)
    {
        _sim = simulator ?? new DeterministicAudienceSimulator();
        EngagementFloor = engagementFloor;
        AfterSeconds = afterSeconds;
    }

    public string Label => ValidatorLabelMapper.LabelAudienceDisengagement;
    public bool   HardFail => false;

    public string? Inspect(NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory, NarrativeState latest)
    {
        if (latest.CurrentTimeSeconds <= AfterSeconds) return null;
        var audience = AudienceTrajectory.Replay(_sim, graph, trajectory);
        if (audience.Count == 0) return null;
        var current = audience[^1];
        if (current.Engagement < EngagementFloor)
        {
            return $"Audience disengagement at {latest.CurrentTimeSeconds}s: " +
                   $"engagement={current.Engagement:F3} below floor={EngagementFloor:F2}.";
        }
        return null;
    }
}
