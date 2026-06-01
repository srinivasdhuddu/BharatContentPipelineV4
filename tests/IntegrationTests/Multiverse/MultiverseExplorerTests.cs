// RCOS-L7.5 — Cinematic Multiverse Explorer integration gate.
//
// Pins the DoD for KAN-365:
//   * 5..20 variants per beat — both bounds exercised.
//   * Each variant is a real signed E49 ErseProposalBundle whose
//     proposals + bundle verify under (E=17, N=3233).
//   * Each variant's emotion/pacing/balance/aggregate score lives in
//     [0..1000] and is byte-deterministic on re-run.
//   * Selected variant is the argmax aggregate; tie-break by lowest index.
//   * MultiverseSelectionBundle signature verifies; tamper breaks it.
//   * Below-floor (4) and above-ceiling (21) variant counts are refused.

using System;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Erse.V1;
using SharedLibrary.Intelligence.Multiverse.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Multiverse;

[Trait("Phase", "Multiverse-L7.5")]
public sealed class MultiverseExplorerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string JobId = "job_kan_365_multiverse_test";
    private const int BeatIndex = 7;

    private static string SeedHash()
        => Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes("rcos-l7.5-multiverse-test-seed"), 32).Digest);

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(12)]
    [InlineData(20)]
    public void Explore_Produces_Signed_Selection_For_Charter_Counts(int variantCount)
    {
        var seed = SeedHash();
        var bundle = CinematicMultiverseExplorer.Explore(JobId, BeatIndex, seed, variantCount, D, E, N);

        bundle.Schema.Should().Be(MultiverseSelectionBundle.SchemaTag);
        bundle.VariantCount.Should().Be(variantCount);
        bundle.Variants.Length.Should().Be(variantCount);
        bundle.ParentSeedHashBlake2b.Should().Be(seed);
        bundle.FrontierMerkleHashBlake2b.Should().HaveLength(64);
        bundle.SelectionHashBlake2b.Should().HaveLength(64);

        MultiverseSelectionBundleSigner.Verify(bundle, E, N).Should().BeTrue();

        // Variants are canonical-ordered, distinct child seeds, distinct bundle hashes.
        bundle.Variants.Select(v => v.VariantIndex).Should().BeEquivalentTo(Enumerable.Range(0, variantCount));
        bundle.Variants.Select(v => v.ChildSeedHashBlake2b).Distinct().Count().Should().Be(variantCount);
        bundle.Variants.Select(v => v.BundleHashBlake2b).Distinct().Count().Should().Be(variantCount);

        // Score bounds — every axis in [0..1000].
        foreach (var v in bundle.Variants)
        {
            v.EmotionScoreThousandths.Should().BeInRange(0, 1000);
            v.PacingScoreThousandths.Should().BeInRange(0, 1000);
            v.BalanceScoreThousandths.Should().BeInRange(0, 1000);
            v.AggregateScoreThousandths.Should().BeInRange(0, 1000);
        }

        // Selection rule: argmax aggregate, tie-break by lowest index.
        int max = bundle.Variants.Max(v => v.AggregateScoreThousandths);
        int firstMaxIndex = bundle.Variants.First(v => v.AggregateScoreThousandths == max).VariantIndex;
        bundle.SelectedVariantIndex.Should().Be(firstMaxIndex);
        bundle.SelectedAggregateScoreThousandths.Should().Be(max);
        bundle.SelectedVariantBundleHashBlake2b
            .Should().Be(bundle.Variants[firstMaxIndex].BundleHashBlake2b);
    }

    [Fact]
    public void Explore_Is_Byte_Deterministic_On_Replay()
    {
        var seed = SeedHash();
        var a = CinematicMultiverseExplorer.Explore(JobId, BeatIndex, seed, 12, D, E, N);
        var b = CinematicMultiverseExplorer.Explore(JobId, BeatIndex, seed, 12, D, E, N);

        a.SelectionHashBlake2b.Should().Be(b.SelectionHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrontierMerkleHashBlake2b.Should().Be(b.FrontierMerkleHashBlake2b);
        a.SelectedVariantIndex.Should().Be(b.SelectedVariantIndex);
    }

    [Fact]
    public void Each_Variant_Backs_To_A_Verifying_E49_Bundle()
    {
        // The MultiverseExplorer is required to score the REAL E49 axis output.
        // Regenerate each variant's underlying ErseProposalBundle deterministically
        // and assert it (and all its proposals) verify.
        var seed = SeedHash();
        var bundle = CinematicMultiverseExplorer.Explore(JobId, BeatIndex, seed, 8, D, E, N);

        foreach (var v in bundle.Variants)
        {
            var derivedSeed = CinematicMultiverseExplorer.DeriveChildSeed(seed, BeatIndex, v.VariantIndex);
            derivedSeed.Should().Be(v.ChildSeedHashBlake2b);

            var erse = DeterministicErseProposer.BuildAndSign(JobId, BeatIndex, derivedSeed, D, E, N);
            erse.BundleHashBlake2b.Should().Be(v.BundleHashBlake2b);
            ErseProposalBundleSigner.Verify(erse, E, N).Should().BeTrue();
            foreach (var p in erse.Proposals)
                ErseProposalSigner.Verify(p, E, N).Should().BeTrue();
        }
    }

    [Fact]
    public void Tampered_Selection_Index_Breaks_Verify()
    {
        var bundle = CinematicMultiverseExplorer.Explore(JobId, BeatIndex, SeedHash(), 10, D, E, N);

        int other = bundle.SelectedVariantIndex == 0 ? 1 : 0;
        var tampered = bundle with { SelectedVariantIndex = other };
        MultiverseSelectionBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Selected_Hash_Breaks_Verify()
    {
        var bundle = CinematicMultiverseExplorer.Explore(JobId, BeatIndex, SeedHash(), 10, D, E, N);
        var tampered = bundle with { SelectedVariantBundleHashBlake2b = "ALIEN-HASH" };
        MultiverseSelectionBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(21)]
    [InlineData(100)]
    public void Explore_Refuses_Out_Of_Charter_Variant_Count(int variantCount)
    {
        Action act = () =>
            CinematicMultiverseExplorer.Explore(JobId, BeatIndex, SeedHash(), variantCount, D, E, N);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithMessage("*variant-count-out-of-charter-range*");
    }
}
