// Phase F - PossibilityExplorer tests.
// Gate test: best-variant selection deterministic; replay yields
// identical bundle hash; tampered bundle breaks verify.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

namespace IntegrationTests.Cinema.Mythogenesis;

public class PossibilityExplorerTests
{
    private static PossibilityBundle Run(int variantCount = 4, int motifSeed = 11, double divinity = 0.7, double grief = 0.2)
    {
        var request = PhaseFFixtures.SignedRequest();
        var tensor = PhaseFFixtures.SignedTensor(
            tension: 0.3, divinity: divinity, grief: grief, intimacy: 0.6,
            awe: 0.6, fear: 0.2, hope: 0.7, warPressure: 0.2);
        var plan = PhaseFFixtures.SignedPlan(tensor);
        return PossibilityExplorer.Explore(
            request, tensor, plan, PhaseFFixtures.FrameBytes,
            "shot_f1", "embodiment_krishna", ArchetypeKind.Hero,
            motifSeed: motifSeed, variantCount: variantCount,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
    }

    [Fact]
    public void Sign_verify_roundtrip_holds()
    {
        var bundle = Run();
        PossibilityExplorer.Verify(bundle, PhaseFFixtures.E, PhaseFFixtures.N).Should().BeTrue();
        bundle.Schema.Should().Be(PossibilityBundle.SchemaTag);
        bundle.VariantCount.Should().Be(4);
        bundle.Variants.Length.Should().Be(4);
        bundle.SourceRequestHashBlake2b.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Replay_yields_identical_bundle_hash()
    {
        var a = Run();
        var b = Run();
        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.BestVariantIndex.Should().Be(b.BestVariantIndex);
        a.BestTensorHashBlake2b.Should().Be(b.BestTensorHashBlake2b);
    }

    [Fact]
    public void Best_variant_selection_is_deterministic_across_seeds()
    {
        // Different motifSeed -> different variant tensor space -> can
        // legitimately pick a different best index, but each individual
        // seed must be stable across runs.
        var a1 = Run(motifSeed: 11);
        var a2 = Run(motifSeed: 11);
        var b1 = Run(motifSeed: 99);
        var b2 = Run(motifSeed: 99);
        a1.BestVariantIndex.Should().Be(a2.BestVariantIndex);
        b1.BestVariantIndex.Should().Be(b2.BestVariantIndex);
        a1.BundleHashBlake2b.Should().Be(a2.BundleHashBlake2b);
        b1.BundleHashBlake2b.Should().Be(b2.BundleHashBlake2b);
    }

    [Fact]
    public void All_variants_carry_signed_tensor_and_critique_hashes()
    {
        var bundle = Run(variantCount: 5);
        bundle.Variants.Length.Should().Be(5);
        foreach (var v in bundle.Variants)
        {
            v.TensorHashBlake2b.Should().NotBeNullOrEmpty();
            v.CritiqueHashBlake2b.Should().NotBeNullOrEmpty();
            v.AggregateScore.Should().BeInRange(0.0, 1.0);
        }
        // Variant 0 is the canonical base tensor (no perturbation).
        bundle.Variants[0].VariantIndex.Should().Be(0);
    }

    [Fact]
    public void Variant_count_out_of_range_is_rejected()
    {
        var act1 = () => Run(variantCount: PossibilityBundle.MinVariants - 1);
        var act2 = () => Run(variantCount: PossibilityBundle.MaxVariants + 1);
        act1.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*variant-count-out-of-range*");
        act2.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*variant-count-out-of-range*");
    }

    [Fact]
    public void Tampered_bundle_breaks_verify()
    {
        var bundle = Run();
        var tampered = bundle with { BestAggregateScore = bundle.BestAggregateScore + 0.01 };
        PossibilityExplorer.Verify(tampered, PhaseFFixtures.E, PhaseFFixtures.N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_request_is_refused()
    {
        var request = CinemaOsRequestSigner.Assemble(
            "job_unsigned",
            SharedLibrary.Intelligence.Cinema.V1.StoryCategory.T7KrishnaArjunaMythology,
            SharedLibrary.Intelligence.Cinema.V1.NativityLane.N13Sanskrit,
            SharedLibrary.Intelligence.Cinema.V1.OutputFormat.F6MythologicalRuntime,
            SharedLibrary.Intelligence.Cinema.V1.DimensionalStyle.Dim3DPlus25D,
            seed: 1, utcIso: PhaseFFixtures.FixedUtcIso);
        var tensor = PhaseFFixtures.SignedTensor();
        var plan = PhaseFFixtures.SignedPlan(tensor);
        var act = () => PossibilityExplorer.Explore(
            request, tensor, plan, PhaseFFixtures.FrameBytes,
            "shot_f1", "embodiment_krishna", ArchetypeKind.Hero,
            motifSeed: 1, variantCount: 2,
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*request-unsigned*");
    }

    [Fact]
    public void Reason_trace_namespace_is_locked()
    {
        PossibilityExplorer.Ns.Should().Be("cinema.myth.possibility");
        PossibilityExplorer.Reason("bar").Should().Be("cinema.myth.possibility|bar");
    }
}
