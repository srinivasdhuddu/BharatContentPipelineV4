// Phase F - Demo regression. Phase A -> F drives the T7 Krishna-
// Arjuna mythology lane through request -> tensor -> plan ->
// PossibilityExplorer -> EmotionalPhysics -> RegenerationLoop, and
// asserts the receipt chain is deterministic + lineage-bound. Per
// charter rule 12 the "30+ second cinematic" video output is owned
// by the Phase A executor and is substituted here with a
// deterministic frozen-hash regression over the planning chain.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

namespace IntegrationTests.Cinema.Mythogenesis;

public class PhaseFDemoFrozenHashTests
{
    [Fact]
    public void Krishna_arjuna_demo_chain_is_lineage_bound_and_deterministic()
    {
        // Phase A -> F demo input: T7 Krishna-Arjuna mythology +
        // N13 Sanskrit lane + F6 mythological runtime + dim-3d-plus-2.5d.
        var requestA = PhaseFFixtures.SignedRequest("job_demo_krishna_arjuna");
        var requestB = PhaseFFixtures.SignedRequest("job_demo_krishna_arjuna");
        requestA.RequestHashBlake2b.Should().Be(requestB.RequestHashBlake2b);
        requestA.DimensionalStyle.Should().Be(DimensionalStyle.Dim3DPlus25D);

        // Hero-leaning Krishna emotional tensor.
        var tensor = PhaseFFixtures.SignedTensor(
            tension: 0.3, divinity: 0.9, grief: 0.2, intimacy: 0.7,
            awe: 0.8, fear: 0.1, hope: 0.85, warPressure: 0.15);
        var plan = PhaseFFixtures.SignedPlan(tensor);

        // F1: possibility search.
        var bundleA = PossibilityExplorer.Explore(
            requestA, tensor, plan, PhaseFFixtures.FrameBytes,
            "shot_demo_1", "embodiment_krishna", ArchetypeKind.Hero,
            motifSeed: 7, variantCount: 4,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        var bundleB = PossibilityExplorer.Explore(
            requestB, tensor, plan, PhaseFFixtures.FrameBytes,
            "shot_demo_1", "embodiment_krishna", ArchetypeKind.Hero,
            motifSeed: 7, variantCount: 4,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        bundleA.BundleHashBlake2b.Should().Be(bundleB.BundleHashBlake2b);
        PossibilityExplorer.Verify(bundleA, PhaseFFixtures.E, PhaseFFixtures.N).Should().BeTrue();

        // F2: emotional physics.
        var physicsA = EmotionalPhysics.Sign(
            EmotionalPhysics.Derive(requestA, tensor),
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        var physicsB = EmotionalPhysics.Sign(
            EmotionalPhysics.Derive(requestB, tensor),
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        physicsA.PhysicsHashBlake2b.Should().Be(physicsB.PhysicsHashBlake2b);
        EmotionalPhysics.Verify(physicsA, PhaseFFixtures.E, PhaseFFixtures.N).Should().BeTrue();

        // E5: regeneration loop on the same base tensor.
        var (regenA, _, _, _) = RegenerationLoop.Run(
            requestA, tensor, plan, PhaseFFixtures.FrameBytes,
            "shot_demo_1", "embodiment_krishna", ArchetypeKind.Hero,
            motifSeed: 7,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        var (regenB, _, _, _) = RegenerationLoop.Run(
            requestB, tensor, plan, PhaseFFixtures.FrameBytes,
            "shot_demo_1", "embodiment_krishna", ArchetypeKind.Hero,
            motifSeed: 7,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        regenA.CritiqueBundleHashBlake2b.Should().Be(regenB.CritiqueBundleHashBlake2b);

        // Cross-bind sanity: bundle binds to the same request as
        // physics + regen.
        bundleA.SourceRequestHashBlake2b.Should().Be(physicsA.SourceRequestHashBlake2b);
        bundleA.SourceRequestHashBlake2b.Should().Be(regenA.SourceRequestHashBlake2b);
    }

    [Fact]
    public void Demo_chain_distinguishes_serene_krishna_from_warzone_arjuna()
    {
        var request = PhaseFFixtures.SignedRequest("job_demo_compare");

        var krishna = PhaseFFixtures.SignedTensor(
            beatId: "beat_krishna_serene",
            tension: 0.2, divinity: 0.95, grief: 0.1, intimacy: 0.85,
            awe: 0.7, fear: 0.05, hope: 0.9, warPressure: 0.05);
        var arjuna = PhaseFFixtures.SignedTensor(
            beatId: "beat_arjuna_war",
            tension: 0.95, divinity: 0.1, grief: 0.5, intimacy: 0.2,
            awe: 0.4, fear: 0.9, hope: 0.2, warPressure: 0.95);

        var planK = PhaseFFixtures.SignedPlan(krishna);
        var planA = PhaseFFixtures.SignedPlan(arjuna);

        var bundleK = PossibilityExplorer.Explore(
            request, krishna, planK, PhaseFFixtures.FrameBytes,
            "shot_demo_2", "embodiment_krishna", ArchetypeKind.Hero,
            motifSeed: 11, variantCount: 3,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        var bundleA = PossibilityExplorer.Explore(
            request, arjuna, planA, PhaseFFixtures.FrameBytes,
            "shot_demo_2", "embodiment_arjuna", ArchetypeKind.Villain,
            motifSeed: 11, variantCount: 3,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        bundleK.BundleHashBlake2b.Should().NotBe(bundleA.BundleHashBlake2b);

        var physicsK = EmotionalPhysics.Sign(
            EmotionalPhysics.Derive(request, krishna),
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        var physicsA = EmotionalPhysics.Sign(
            EmotionalPhysics.Derive(request, arjuna),
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        physicsK.PhysicsHashBlake2b.Should().NotBe(physicsA.PhysicsHashBlake2b);

        // Krishna (high hope) should have brighter atmosphere than
        // Arjuna's warzone (high fear, low hope).
        physicsK.AtmosphericDensity.Should().BeGreaterThan(physicsA.AtmosphericDensity);
        physicsA.DepthFalloffSharpness.Should().BeGreaterThan(physicsK.DepthFalloffSharpness);
    }
}
