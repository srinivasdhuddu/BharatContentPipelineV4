using FluentAssertions;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using Xunit;

namespace IntegrationTests.Narrative.Audience;

/// <summary>BNOS Commit 14 — pins the deterministic update rules of <see cref="DeterministicAudienceSimulator"/>.</summary>
public sealed class DeterministicAudienceSimulatorTests
{
    private static NarrativeNode Node(NarrativePhase phase, int duration, string emotion = "tension", int chars = 1)
    {
        var characters = new string[chars];
        for (var i = 0; i < chars; i++) characters[i] = $"c{i}";
        return new NarrativeNode($"n_{phase}", NodeType.Linear, phase, duration, emotion, characters, NodePayload.Empty);
    }

    [Fact]
    public void Name_Is_Locked()
    {
        new DeterministicAudienceSimulator().Name.Should().Be("deterministic-audience-v1");
    }

    [Fact]
    public void Step_Is_Deterministic_Same_Input_Same_Output()
    {
        var sim = new DeterministicAudienceSimulator();
        var a = sim.Step(AudienceState.Initial, Node(NarrativePhase.Conflict, 60));
        var b = sim.Step(AudienceState.Initial, Node(NarrativePhase.Conflict, 60));
        a.Should().Be(b);
    }

    [Fact]
    public void Hook_Phase_Raises_Engagement()
    {
        var sim = new DeterministicAudienceSimulator();
        var next = sim.Step(AudienceState.Initial, Node(NarrativePhase.Hook, 30, "wonder"));
        next.Engagement.Should().BeGreaterThan(AudienceState.Initial.Engagement);
    }

    [Fact]
    public void Setup_Phase_Lowers_Engagement_Slightly()
    {
        var sim = new DeterministicAudienceSimulator();
        var next = sim.Step(AudienceState.Initial, Node(NarrativePhase.Setup, 30, "calm"));
        next.Engagement.Should().BeLessThan(AudienceState.Initial.Engagement);
    }

    [Fact]
    public void Charged_Emotion_Raises_Resonance_Calm_Decays_It()
    {
        var sim = new DeterministicAudienceSimulator();
        var charged = sim.Step(AudienceState.Initial, Node(NarrativePhase.Conflict, 30, "fear"));
        var calm    = sim.Step(AudienceState.Initial, Node(NarrativePhase.Setup, 30, "calm"));
        charged.EmotionalResonance.Should().BeGreaterThan(AudienceState.Initial.EmotionalResonance);
        calm.EmotionalResonance.Should().BeLessThan(AudienceState.Initial.EmotionalResonance);
    }

    [Fact]
    public void Fatigue_Is_Monotone_Outside_Resolution()
    {
        var sim = new DeterministicAudienceSimulator();
        var s = AudienceState.Initial;
        for (var i = 0; i < 10; i++)
        {
            var next = sim.Step(s, Node(NarrativePhase.Conflict, 60));
            next.Fatigue.Should().BeGreaterThanOrEqualTo(s.Fatigue);
            s = next;
        }
    }

    [Fact]
    public void Resolution_Phase_Reduces_CognitiveLoad_And_Fatigue()
    {
        var sim = new DeterministicAudienceSimulator();
        var hot = AudienceState.Create(0.5, 0.5, 0.7, 0.5);
        var next = sim.Step(hot, Node(NarrativePhase.Resolution, 60, "relief"));
        next.CognitiveLoad.Should().BeLessThan(hot.CognitiveLoad);
        // 60s ramp = +0.10 fatigue; Resolution relief = -0.08 → net +0.02.
        // Without Resolution relief, fatigue would land at hot.Fatigue + 0.10.
        var unreliveed = hot.Fatigue + 60.0 / DeterministicAudienceSimulator.FatigueTimeBase;
        next.Fatigue.Should().BeLessThan(unreliveed);
    }

    [Fact]
    public void Multiple_Characters_Long_Duration_Drive_Cognitive_Load_Up()
    {
        var sim = new DeterministicAudienceSimulator();
        var heavy = sim.Step(AudienceState.Initial, Node(NarrativePhase.Conflict, 120, "tension", chars: 4));
        var light = sim.Step(AudienceState.Initial, Node(NarrativePhase.Conflict, 30, "tension", chars: 1));
        heavy.CognitiveLoad.Should().BeGreaterThan(light.CognitiveLoad);
    }

    [Fact]
    public void Output_Always_Clamped_To_Unit_Interval()
    {
        var sim = new DeterministicAudienceSimulator();
        // Drive to extremes — many heavy beats.
        var s = AudienceState.Initial;
        for (var i = 0; i < 50; i++)
            s = sim.Step(s, Node(NarrativePhase.Peak, 120, "ecstasy", chars: 6));
        s.Engagement.Should().BeInRange(0.0, 1.0);
        s.EmotionalResonance.Should().BeInRange(0.0, 1.0);
        s.CognitiveLoad.Should().BeInRange(0.0, 1.0);
        s.Fatigue.Should().BeInRange(0.0, 1.0);
    }
}
