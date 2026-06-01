using FluentAssertions;
using SharedLibrary.Narrative.Energy;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;
using Xunit;

namespace IntegrationTests.Narrative.Energy;

/// <summary>
/// BNOS Commit 3 — tests for <see cref="EnergyEngine"/>.
/// All tests pure: no I/O, no DB, no clock.
/// </summary>
public class EnergyEngineTests
{
    private static NarrativeNode Node(NarrativePhase phase, int duration = 60, NodePayload? payload = null) =>
        new(
            Id: $"n_{phase}",
            Type: NodeType.Linear,
            Phase: phase,
            DurationSeconds: duration,
            Emotion: "calm",
            Characters: new[] { "hero" },
            Payload: payload ?? NodePayload.Empty);

    [Fact]
    public void Default_Constants_Are_Non_Negative()
    {
        var e = EnergyEngine.Default;
        e.ConflictTensionCoupling.Should().BeGreaterOrEqualTo(0);
        e.TensionDecay.Should().BeGreaterOrEqualTo(0);
        e.ConflictDecay.Should().BeGreaterOrEqualTo(0);
        e.DialogueDecay.Should().BeGreaterOrEqualTo(0);
        e.NormalisationSeconds.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Step_Applies_Phase_Default_Delta_From_Neutral()
    {
        var engine = EnergyEngine.Default;
        var result = engine.Step(EnergyState.Neutral, Node(NarrativePhase.Conflict, duration: 60), 60);

        // Phase default for Conflict = (+0.20, +0.15, +0.15). With dt_norm = 1.0:
        //   tension  = 0 + 0.20 + 0.05 * 0 * 1 - 0.02 * 1 = 0.18
        //   conflict = 0 + 0.15 - 0.04 * 1 = 0.11
        //   dialogue = 0 + 0.15 - 0.06 * 1 = 0.09
        result.Tension.Should().BeApproximately(0.18, 1e-9);
        result.Conflict.Should().BeApproximately(0.11, 1e-9);
        result.DialoguePressure.Should().BeApproximately(0.09, 1e-9);
    }

    [Fact]
    public void Step_Honours_Per_Node_Overrides()
    {
        var engine = EnergyEngine.Default;
        var node = Node(NarrativePhase.Setup, duration: 60, payload: new NodePayload(
            TensionDeltaOverride: 0.50,
            ConflictDeltaOverride: 0.00,
            DialoguePressureDeltaOverride: 0.00));

        var result = engine.Step(EnergyState.Neutral, node, 60);

        // tension = 0 + 0.50 - 0.02 = 0.48; conflict / dialogue stay at -decay -> clamped to 0
        result.Tension.Should().BeApproximately(0.48, 1e-9);
        result.Conflict.Should().Be(0);
        result.DialoguePressure.Should().Be(0);
    }

    [Fact]
    public void Step_Couples_Conflict_Into_Tension()
    {
        // Start with conflict=1.0, run a Setup node (tension delta=+0.05). Coupling pumps tension extra.
        var engine = EnergyEngine.Default;
        var start = new EnergyState(Tension: 0.0, Conflict: 1.0, DialoguePressure: 0.0);
        var result = engine.Step(start, Node(NarrativePhase.Setup, duration: 60), 60);

        // tension = 0 + 0.05 + 0.05 * 1.0 * 1.0 - 0.02 = 0.08
        result.Tension.Should().BeApproximately(0.08, 1e-9);
    }

    [Fact]
    public void Step_Decays_All_Three_Energies_When_No_Delta()
    {
        // Resolution phase has negative deltas — combined with decay we should fall fast.
        var engine = EnergyEngine.Default;
        var start = new EnergyState(Tension: 0.5, Conflict: 0.5, DialoguePressure: 0.5);
        var result = engine.Step(start, Node(NarrativePhase.Resolution, duration: 60), 60);

        result.Tension.Should().BeLessThan(start.Tension);
        result.Conflict.Should().BeLessThan(start.Conflict);
        result.DialoguePressure.Should().BeLessThan(start.DialoguePressure);
    }

    [Fact]
    public void Step_Clamps_To_Saturation_Ceiling()
    {
        var engine = EnergyEngine.Default;
        var start = new EnergyState(Tension: 1.4, Conflict: 1.4, DialoguePressure: 1.4);
        var node = Node(NarrativePhase.Peak, duration: 60, payload: new NodePayload(
            TensionDeltaOverride: 5.0,
            ConflictDeltaOverride: 5.0,
            DialoguePressureDeltaOverride: 5.0));

        var result = engine.Step(start, node, 60);

        result.Tension.Should().Be(EnergyState.SaturationCeiling);
        result.Conflict.Should().Be(EnergyState.SaturationCeiling);
        result.DialoguePressure.Should().Be(EnergyState.SaturationCeiling);
    }

    [Fact]
    public void Step_Clamps_At_Zero_Floor()
    {
        var engine = EnergyEngine.Default;
        var start = new EnergyState(Tension: 0.01, Conflict: 0.01, DialoguePressure: 0.01);
        var node = Node(NarrativePhase.Resolution, duration: 60);

        var result = engine.Step(start, node, 60);

        result.Tension.Should().Be(EnergyState.MinimumValue);
        result.Conflict.Should().Be(EnergyState.MinimumValue);
        result.DialoguePressure.Should().Be(EnergyState.MinimumValue);
    }

    [Fact]
    public void Step_Is_Deterministic()
    {
        var engine = EnergyEngine.Default;
        var node = Node(NarrativePhase.RisingConflict, duration: 90);
        var start = new EnergyState(Tension: 0.3, Conflict: 0.4, DialoguePressure: 0.2);

        var a = engine.Step(start, node, 90);
        var b = engine.Step(start, node, 90);

        b.Should().Be(a);
    }

    [Fact]
    public void Step_With_Zero_Coupling_And_Decay_Recovers_Bare_Additive_Behaviour()
    {
        // Strict superset claim: zero coupling + zero decay == old additive Commit-1 semantics.
        var engine = new EnergyEngine(0.0, 0.0, 0.0, 0.0, normalisationSeconds: 60.0);
        var start = new EnergyState(Tension: 0.10, Conflict: 0.20, DialoguePressure: 0.05);
        var node = Node(NarrativePhase.Conflict, duration: 60);

        var result = engine.Step(start, node, 60);

        // Bare additive: + (0.20, 0.15, 0.15)
        result.Tension.Should().BeApproximately(0.30, 1e-9);
        result.Conflict.Should().BeApproximately(0.35, 1e-9);
        result.DialoguePressure.Should().BeApproximately(0.20, 1e-9);
    }

    [Fact]
    public void Step_Scales_Decay_By_Dt()
    {
        // Same node, half the duration -> half the dt_norm -> half the decay.
        var engine = new EnergyEngine(
            conflictTensionCoupling: 0.0,
            tensionDecay: 0.10,
            conflictDecay: 0.10,
            dialogueDecay: 0.10,
            normalisationSeconds: 60.0);

        var start = new EnergyState(0.5, 0.5, 0.5);
        var node = Node(NarrativePhase.Setup, duration: 60); // delta (+0.05, 0, +0.05)

        var fullStep = engine.Step(start, node, 60);
        var halfStep = engine.Step(start, node, 30);

        // Full: T = 0.5 + 0.05 - 0.10 = 0.45 ; Half: T = 0.5 + 0.05 - 0.05 = 0.50
        fullStep.Tension.Should().BeApproximately(0.45, 1e-9);
        halfStep.Tension.Should().BeApproximately(0.50, 1e-9);
    }

    [Fact]
    public void Constructor_Rejects_Negative_Constants()
    {
        var act = () => new EnergyEngine(-0.1, 0.0, 0.0, 0.0, 60.0);
        act.Should().Throw<System.ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Constructor_Rejects_NonPositive_NormalisationSeconds()
    {
        var act = () => new EnergyEngine(0.0, 0.0, 0.0, 0.0, 0.0);
        act.Should().Throw<System.ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Step_Rejects_Negative_Duration()
    {
        var act = () => EnergyEngine.Default.Step(EnergyState.Neutral, Node(NarrativePhase.Setup), -1);
        act.Should().Throw<System.ArgumentOutOfRangeException>();
    }
}
