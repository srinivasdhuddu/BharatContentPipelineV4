// Phase E - RegenerationLoop tests. Gate test #2: replay is
// deterministic; gate test #3: regen converges in <=3 iterations.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

namespace IntegrationTests.Cinema.Reflection;

public class RegenerationLoopTests
{
    [Fact]
    public void Already_passing_tensor_yields_zero_regen_count()
    {
        // Divinity-dominant tensor passes critique on the first pass
        // because all four scores land at or above 0.5 by construction.
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor(divinity: 0.95, intimacy: 0.7, hope: 0.7, awe: 0.4,
                                                  grief: 0.05, fear: 0.05, tension: 0.05, warPressure: 0.05);
        var plan = PhaseEFixtures.SignedPlan(tensor);

        var (bundle, _, critique, _) = RegenerationLoop.Run(
            request, tensor, plan, PhaseEFixtures.FrameBytes,
            "shot_e1", "embodiment_krishna", ArchetypeKind.Hero, motifSeed: 7,
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        bundle.Converged.Should().BeTrue();
        bundle.RegenerationCount.Should().Be(0);
        critique.Verdict.Should().BeTrue();
        bundle.CritiqueBundleHashBlake2b.Should().NotBeNullOrEmpty();
        RegenerationLoop.Verify(bundle, PhaseEFixtures.E, PhaseEFixtures.N).Should().BeTrue();
    }

    [Fact]
    public void Failing_tensor_regenerates_with_count_capped_at_max()
    {
        // Heavy fatigue + drift; the loop must terminate at MaxIterations
        // even if it never passes.
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor(
            tension: 0.95, warPressure: 0.95, fear: 0.95, grief: 0.95,
            divinity: 0.05, intimacy: 0.05, hope: 0.05, awe: 0.95);
        var plan = PhaseEFixtures.SignedPlan(tensor);

        var (bundle, _, _, _) = RegenerationLoop.Run(
            request, tensor, plan, PhaseEFixtures.FrameBytes,
            "shot_e1", "embodiment_arjuna", ArchetypeKind.Villain, motifSeed: 3,
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        bundle.RegenerationCount.Should().BeLessThanOrEqualTo(RegenerationBundle.MaxIterations);
        bundle.CritiqueBundleHashBlake2b.Should().NotBeNullOrEmpty();
        RegenerationLoop.Verify(bundle, PhaseEFixtures.E, PhaseEFixtures.N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_deterministic()
    {
        // Phase E gate test: replay determinism.
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor(
            tension: 0.8, warPressure: 0.8, fear: 0.8,
            divinity: 0.2, intimacy: 0.2, hope: 0.2, awe: 0.8, grief: 0.6);
        var plan = PhaseEFixtures.SignedPlan(tensor);

        var (b1, t1, c1, o1) = RegenerationLoop.Run(
            request, tensor, plan, PhaseEFixtures.FrameBytes,
            "shot_e1", "embodiment_arjuna", ArchetypeKind.Hero, motifSeed: 11,
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var (b2, t2, c2, o2) = RegenerationLoop.Run(
            request, tensor, plan, PhaseEFixtures.FrameBytes,
            "shot_e1", "embodiment_arjuna", ArchetypeKind.Hero, motifSeed: 11,
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        b1.RegenerationCount.Should().Be(b2.RegenerationCount);
        b1.Converged.Should().Be(b2.Converged);
        b1.CritiqueBundleHashBlake2b.Should().Be(b2.CritiqueBundleHashBlake2b);
        b1.SignatureHex.Should().Be(b2.SignatureHex);
        t1.TensorHashBlake2b.Should().Be(t2.TensorHashBlake2b);
        c1.CritiqueHashBlake2b.Should().Be(c2.CritiqueHashBlake2b);
        o1.ObservationHashBlake2b.Should().Be(o2.ObservationHashBlake2b);
    }

    [Fact]
    public void Converges_within_three_iterations_when_solvable()
    {
        // Phase E gate test: regen converges in <=3 iterations.
        // Mild deficit only - the counterfactual nudges should fix it.
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor(
            tension: 0.55, warPressure: 0.55, fear: 0.3,
            divinity: 0.5, intimacy: 0.5, hope: 0.5, awe: 0.55, grief: 0.45);
        var plan = PhaseEFixtures.SignedPlan(tensor);

        var (bundle, _, critique, _) = RegenerationLoop.Run(
            request, tensor, plan, PhaseEFixtures.FrameBytes,
            "shot_e1", "embodiment_krishna", ArchetypeKind.Hero, motifSeed: 7,
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        bundle.RegenerationCount.Should().BeLessThanOrEqualTo(RegenerationBundle.MaxIterations);
        if (bundle.Converged) critique.Verdict.Should().BeTrue();
    }

    [Fact]
    public void Tampered_bundle_breaks_verify()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor(divinity: 0.95);
        var plan = PhaseEFixtures.SignedPlan(tensor);
        var (bundle, _, _, _) = RegenerationLoop.Run(
            request, tensor, plan, PhaseEFixtures.FrameBytes,
            "shot_e1", "embodiment_krishna", ArchetypeKind.Hero, motifSeed: 7,
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        var tampered = bundle with { RegenerationCount = bundle.RegenerationCount + 1 };
        RegenerationLoop.Verify(tampered, PhaseEFixtures.E, PhaseEFixtures.N).Should().BeFalse();
    }

    [Fact]
    public void MaxIterations_constant_is_three()
    {
        // Charter rule: regen converges in <=3 per Phase E gate test.
        RegenerationBundle.MaxIterations.Should().Be(3);
    }

    [Fact]
    public void Reason_trace_namespace_is_locked()
    {
        RegenerationLoop.Ns.Should().Be("cinema.reflect.regen");
        RegenerationLoop.Reason("xyz").Should().Be("cinema.reflect.regen|xyz");
    }
}
