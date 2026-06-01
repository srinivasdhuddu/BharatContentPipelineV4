using FluentAssertions;
using SharedLibrary.Narrative.Agents;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;
using Xunit;

namespace IntegrationTests.Narrative.Agents;

/// <summary>
/// BNOS Commit 3 — tests for <see cref="DefaultCharacterAgent"/>.
/// All tests pure: no I/O, no DB, no clock.
/// </summary>
public class DefaultCharacterAgentTests
{
    private static NarrativeNode Node(NarrativePhase phase = NarrativePhase.Conflict, int duration = 60) =>
        new(
            Id: $"n_{phase}",
            Type: NodeType.Linear,
            Phase: phase,
            DurationSeconds: duration,
            Emotion: "calm",
            Characters: new[] { "hero" },
            Payload: NodePayload.Empty);

    private static AgentContext Ctx(
        CharacterState ch,
        EnergyState e,
        int dt = 60,
        bool hasDialogue = false) =>
        new(ch, e, Node(duration: dt), dt, hasDialogue);

    [Fact]
    public void Resting_With_Neutral_Energy_Stays_Calm_With_Hold_Or_Release()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = CharacterState.Resting("hero");

        var d = agent.Decide(Ctx(ch, EnergyState.Neutral, dt: 60));

        // No tension/conflict/dialogue + relaxation -> stress stays at 0
        d.NextState.Stress.Should().Be(0.0);
        d.NextState.Emotion.Should().BeOneOf("calm");
        d.Intent.Should().BeOneOf(AgentDecision.IntentRelease, AgentDecision.IntentHold);
    }

    [Fact]
    public void High_Tension_Step_Increases_Stress_And_Energy()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = CharacterState.Resting("hero");
        var energy = new EnergyState(Tension: 1.0, Conflict: 0.0, DialoguePressure: 0.0);

        var d = agent.Decide(Ctx(ch, energy, dt: 60));

        d.NextState.Stress.Should().BeGreaterThan(ch.Stress);
        d.NextState.Energy.Should().BeGreaterThan(ch.Energy);
    }

    [Fact]
    public void Stress_Above_Threshold_Flips_To_Desperation_Collapse()
    {
        var agent = DefaultCharacterAgent.Default;
        // Pre-load stress just below threshold so a single high-tension step pushes us over.
        var ch = new CharacterState("hero", "fear", Energy: 0.7, Stress: 0.75);
        var energy = new EnergyState(Tension: 1.0, Conflict: 1.0, DialoguePressure: 0.0);

        var d = agent.Decide(Ctx(ch, energy, dt: 60));

        d.NextState.Stress.Should().BeGreaterThanOrEqualTo(CharacterState.DesperationThreshold);
        d.NextState.Emotion.Should().Be("desperation");
        d.Intent.Should().Be(AgentDecision.IntentCollapse);
    }

    [Fact]
    public void High_Conflict_With_Mid_Stress_Goes_To_Fear_Escalate()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = new CharacterState("hero", "calm", Energy: 0.5, Stress: 0.55);
        var energy = new EnergyState(Tension: 0.2, Conflict: 0.7, DialoguePressure: 0.0);

        var d = agent.Decide(Ctx(ch, energy, dt: 60));

        d.NextState.Emotion.Should().Be("fear");
        d.Intent.Should().Be(AgentDecision.IntentEscalate);
    }

    [Fact]
    public void Mid_Conflict_With_Low_Stress_Goes_To_Unease_Escalate()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = new CharacterState("hero", "calm", Energy: 0.5, Stress: 0.0);
        var energy = new EnergyState(Tension: 0.0, Conflict: 0.45, DialoguePressure: 0.0);

        var d = agent.Decide(Ctx(ch, energy, dt: 60));

        d.NextState.Emotion.Should().Be("unease");
        d.Intent.Should().Be(AgentDecision.IntentEscalate);
    }

    [Fact]
    public void Desperation_Falling_Below_Threshold_Transitions_To_Resolve_Release()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = new CharacterState("hero", "desperation", Energy: 0.6, Stress: 0.60);
        // Calm energy + relaxation should drop stress further.
        var energy = new EnergyState(Tension: 0.0, Conflict: 0.0, DialoguePressure: 0.0);

        var d = agent.Decide(Ctx(ch, energy, dt: 60));

        d.NextState.Stress.Should().BeLessThan(CharacterState.DesperationThreshold);
        d.NextState.Emotion.Should().Be("resolve");
        d.Intent.Should().Be(AgentDecision.IntentRelease);
    }

    [Fact]
    public void Decide_Is_Deterministic()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = new CharacterState("hero", "calm", Energy: 0.4, Stress: 0.3);
        var energy = new EnergyState(0.5, 0.4, 0.2);

        var a = agent.Decide(Ctx(ch, energy, dt: 45, hasDialogue: true));
        var b = agent.Decide(Ctx(ch, energy, dt: 45, hasDialogue: true));

        b.Should().Be(a);
    }

    [Fact]
    public void Stress_Is_Clamped_To_Unit_Interval()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = new CharacterState("hero", "fear", Energy: 0.9, Stress: 0.95);
        var energy = new EnergyState(1.5, 1.5, 1.5);

        var d = agent.Decide(Ctx(ch, energy, dt: 600, hasDialogue: true));

        d.NextState.Stress.Should().BeLessThanOrEqualTo(1.0);
        d.NextState.Stress.Should().BeGreaterThanOrEqualTo(0.0);
        d.NextState.Energy.Should().BeLessThanOrEqualTo(1.0);
        d.NextState.Energy.Should().BeGreaterThanOrEqualTo(0.0);
    }

    [Fact]
    public void Dialogue_Flag_Increases_Stress_When_Dialogue_Pressure_Is_High()
    {
        var agent = DefaultCharacterAgent.Default;
        // Pre-load stress so neither branch is clamped at the zero floor.
        var ch = new CharacterState("hero", "calm", Energy: 0.5, Stress: 0.5);
        var energy = new EnergyState(Tension: 0.0, Conflict: 0.0, DialoguePressure: 1.0);

        var withDialogue = agent.Decide(Ctx(ch, energy, dt: 60, hasDialogue: true));
        var withoutDialogue = agent.Decide(Ctx(ch, energy, dt: 60, hasDialogue: false));

        withDialogue.NextState.Stress.Should().BeGreaterThan(withoutDialogue.NextState.Stress);
    }

    [Fact]
    public void Character_Id_Is_Preserved()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = new CharacterState("krishna", "calm", Energy: 0.5, Stress: 0.0);

        var d = agent.Decide(Ctx(ch, EnergyState.Neutral));

        d.NextState.Id.Should().Be("krishna");
    }

    [Fact]
    public void Constructor_Rejects_Negative_Constants()
    {
        var act = () => new DefaultCharacterAgent(-0.1, 0, 0, 0, 0, 0, 60.0);
        act.Should().Throw<System.ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Constructor_Rejects_NonPositive_NormalisationSeconds()
    {
        var act = () => new DefaultCharacterAgent(0, 0, 0, 0, 0, 0, normalisationSeconds: 0.0);
        act.Should().Throw<System.ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Decide_Rejects_Negative_Duration()
    {
        var agent = DefaultCharacterAgent.Default;
        var ch = CharacterState.Resting("hero");
        var bad = new AgentContext(ch, EnergyState.Neutral, Node(), DtSeconds: -1, HasDialogue: false);

        var act = () => agent.Decide(bad);
        act.Should().Throw<System.ArgumentOutOfRangeException>();
    }
}
