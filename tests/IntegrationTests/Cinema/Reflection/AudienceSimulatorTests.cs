// Phase E - AudienceSimulator tests. Six observer layers; aggregate
// is mean; refuses unsigned critique; reason-trace pinned.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

namespace IntegrationTests.Cinema.Reflection;

public class AudienceSimulatorTests
{
    private static CritiqueReport BuildCritique(EnsEmotionalTensor tensor)
    {
        var request = PhaseEFixtures.SignedRequest();
        var plan = PhaseEFixtures.SignedPlan(tensor);
        var motion = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(request, tensor, plan, "shot_e1", "embodiment_krishna", ArchetypeKind.Hero),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var att = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(request, tensor, plan, "shot_e1"),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var motif = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", 7),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        return ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, tensor, motion, att, motif, PhaseEFixtures.FrameBytes),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
    }

    [Fact]
    public void Sign_then_Verify_roundtrip_succeeds()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor();
        var c = BuildCritique(tensor);
        var signed = AudienceSimulator.Sign(
            AudienceSimulator.Observe(request, tensor, c),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        AudienceSimulator.Verify(signed, PhaseEFixtures.E, PhaseEFixtures.N).Should().BeTrue();
        signed.SourceCritiqueHashBlake2b.Should().Be(c.CritiqueHashBlake2b);
    }

    [Fact]
    public void All_six_layers_populated_and_aggregate_is_mean()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor(divinity: 0.7, intimacy: 0.7, hope: 0.6, awe: 0.6);
        var c = BuildCritique(tensor);
        var o = AudienceSimulator.Observe(request, tensor, c);

        o.ConsciousResonance.Should().BeInRange(0, 1);
        o.EmotionalResonance.Should().BeInRange(0, 1);
        o.SubconsciousResonance.Should().BeInRange(0, 1);
        o.InstinctiveResonance.Should().BeInRange(0, 1);
        o.PhilosophicalResonance.Should().BeInRange(0, 1);
        o.MemoryResonance.Should().BeInRange(0, 1);

        var mean = (o.ConsciousResonance + o.EmotionalResonance + o.SubconsciousResonance
                  + o.InstinctiveResonance + o.PhilosophicalResonance + o.MemoryResonance) / 6.0;
        o.AggregateResonance.Should().BeApproximately(mean, 1e-9);
    }

    [Fact]
    public void Fear_raises_instinctive_layer()
    {
        var request = PhaseEFixtures.SignedRequest();
        var calm = PhaseEFixtures.SignedTensor(fear: 0.05, tension: 0.05);
        var afraid = PhaseEFixtures.SignedTensor(fear: 0.95, tension: 0.95);

        var oCalm   = AudienceSimulator.Observe(request, calm,   BuildCritique(calm));
        var oAfraid = AudienceSimulator.Observe(request, afraid, BuildCritique(afraid));

        oAfraid.InstinctiveResonance.Should().BeGreaterThan(oCalm.InstinctiveResonance);
    }

    [Fact]
    public void Divinity_raises_subconscious_and_philosophical()
    {
        var request = PhaseEFixtures.SignedRequest();
        var low  = PhaseEFixtures.SignedTensor(divinity: 0.05);
        var high = PhaseEFixtures.SignedTensor(divinity: 0.95);

        var oLow  = AudienceSimulator.Observe(request, low,  BuildCritique(low));
        var oHigh = AudienceSimulator.Observe(request, high, BuildCritique(high));

        oHigh.SubconsciousResonance.Should().BeGreaterThan(oLow.SubconsciousResonance);
        oHigh.PhilosophicalResonance.Should().BeGreaterThan(oLow.PhilosophicalResonance);
    }

    [Fact]
    public void Refuses_unsigned_critique()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor();
        var unsigned = new CritiqueReport(
            Schema: CritiqueReport.SchemaTag,
            JobId: request.JobId,
            EmotionalContinuity: 0.5, PacingFatigue: 0.5, SymbolicCoherence: 0.5, AttentionDrift: 0.5,
            Verdict: true,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourceMotifHashBlake2b: new string('0', 64),
            SourceAttentionHashBlake2b: new string('0', 64),
            SourceMotionHashBlake2b: new string('0', 64),
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            FrameDigestHashBlake2b: new string('0', 64),
            CritiqueHashBlake2b: "",   // unsigned
            SignatureHex: "");

        var act = () => AudienceSimulator.Observe(request, tensor, unsigned);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("cinema.reflect.audience*critique-unsigned*");
    }

    [Fact]
    public void Reason_trace_namespace_is_locked()
    {
        AudienceSimulator.Ns.Should().Be("cinema.reflect.audience");
        AudienceSimulator.Reason("xyz").Should().Be("cinema.reflect.audience|xyz");
    }
}
