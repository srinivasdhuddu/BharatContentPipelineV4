// RCOS-L8 — Kurukshetra world synthesis integration gate.
//
// Pins the DoD for KAN-351:
//   * Procedural Geometry Nodes world (typed node graph, >= 5 nodes,
//     canonical-ordered).
//   * Three charter scale tiers (Intimate/Epic/Cosmic) each synthesise.
//   * Look-dev acceptance — aggregate must clear 500/1000 floor
//     (per KAN-345 §4: "must include look-dev acceptance, not only
//     Geometry Nodes geometry").
//   * Deterministic heightmap + signed bundle, byte-equal on replay.
//   * Tamper detection (terrain stats + look-dev + script hash).
//   * Geometry Nodes Python script is emitted, hash baked into bundle.

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using Xunit;

namespace IntegrationTests.WorldSynthesis;

[Trait("Phase", "WorldSynthesis-L8")]
public sealed class KurukshetraWorldSynthesisTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string JobId = "job_kan_351_kurukshetra_test";

    private static string SeedHash(string label)
        => Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes("rcos-l8-kurukshetra-test-seed:" + label), 32).Digest);

    [Theory]
    [InlineData(WorldScaleTier.Intimate)]
    [InlineData(WorldScaleTier.Epic)]
    [InlineData(WorldScaleTier.Cosmic)]
    public void Synthesise_Produces_Signed_World_For_Each_Scale_Tier(WorldScaleTier tier)
    {
        var seed = SeedHash(tier.ToString());
        var bundle = KurukshetraWorldSynthesizer.Synthesise(JobId, seed, tier, D, E, N);

        bundle.Schema.Should().Be(WorldSynthesisBundle.SchemaTag);
        bundle.WorldId.Should().Be(WorldSynthesisBundle.KurukshetraWorldId);
        bundle.ScaleTier.Should().Be(tier);
        bundle.SeedHashBlake2b.Should().Be(seed);
        bundle.WorldHashBlake2b.Should().HaveLength(64);
        bundle.GeometryNodesScriptHashBlake2b.Should().HaveLength(64);

        WorldSynthesisBundleSigner.Verify(bundle, E, N).Should().BeTrue();

        // Geometry Nodes graph contract — typed ops, canonical-ordered, >= 5 nodes.
        bundle.NodeGraph.Length.Should().BeGreaterThanOrEqualTo(5);
        for (int i = 0; i < bundle.NodeGraph.Length; i++)
            bundle.NodeGraph[i].Index.Should().Be(i);

        // Scatter rules — at least dust + scrub + boulder.
        bundle.ScatterRules.Length.Should().Be(3);
        bundle.ScatterRules[0].Tag.Should().Be("dust");

        // Look-dev acceptance — DoD floor.
        bundle.LookDevAccepted.Should().BeTrue();
        bundle.LookDev.LookDevAggregateThousandths
            .Should().BeGreaterThanOrEqualTo(LookDevPreview.AcceptanceFloorThousandths);
        bundle.LookDev.ContrastScoreThousandths.Should().BeInRange(0, 1000);
        bundle.LookDev.CompositionScoreThousandths.Should().BeInRange(0, 1000);
        bundle.LookDev.AtmosphericScoreThousandths.Should().BeInRange(0, 1000);
        bundle.LookDev.PreviewHeightmapHashBlake2b.Should().HaveLength(64);

        // Terrain stats — range non-degenerate, roughness in 0..1000.
        bundle.Terrain.MaxElevationMillis.Should().BeGreaterThan(bundle.Terrain.MinElevationMillis);
        bundle.Terrain.RoughnessThousandths.Should().BeInRange(0, 1000);
    }

    [Fact]
    public void Synthesise_Is_Byte_Deterministic_On_Replay()
    {
        var seed = SeedHash("replay");
        var a = KurukshetraWorldSynthesizer.Synthesise(JobId, seed, WorldScaleTier.Epic, D, E, N);
        var b = KurukshetraWorldSynthesizer.Synthesise(JobId, seed, WorldScaleTier.Epic, D, E, N);

        a.WorldHashBlake2b.Should().Be(b.WorldHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.GeometryNodesScriptHashBlake2b.Should().Be(b.GeometryNodesScriptHashBlake2b);
        a.Terrain.HeightmapSeedHashBlake2b.Should().Be(b.Terrain.HeightmapSeedHashBlake2b);
        a.LookDev.PreviewHeightmapHashBlake2b.Should().Be(b.LookDev.PreviewHeightmapHashBlake2b);
    }

    [Fact]
    public void Synthesise_Distinguishes_Different_Seeds_And_Tiers()
    {
        var s1 = KurukshetraWorldSynthesizer.Synthesise(JobId, SeedHash("a"), WorldScaleTier.Epic, D, E, N);
        var s2 = KurukshetraWorldSynthesizer.Synthesise(JobId, SeedHash("b"), WorldScaleTier.Epic, D, E, N);
        s1.WorldHashBlake2b.Should().NotBe(s2.WorldHashBlake2b);

        var sIntimate = KurukshetraWorldSynthesizer.Synthesise(JobId, SeedHash("a"), WorldScaleTier.Intimate, D, E, N);
        sIntimate.WorldHashBlake2b.Should().NotBe(s1.WorldHashBlake2b);
        sIntimate.Terrain.WidthMetres.Should().BeLessThan(s1.Terrain.WidthMetres);
    }

    [Fact]
    public void Tampered_Terrain_Roughness_Breaks_Verify()
    {
        var bundle = KurukshetraWorldSynthesizer.Synthesise(JobId, SeedHash("tamper-rough"), WorldScaleTier.Epic, D, E, N);
        var tampered = bundle with { Terrain = bundle.Terrain with { RoughnessThousandths = bundle.Terrain.RoughnessThousandths ^ 0x1 } };
        WorldSynthesisBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Script_Hash_Breaks_Verify()
    {
        var bundle = KurukshetraWorldSynthesizer.Synthesise(JobId, SeedHash("tamper-script"), WorldScaleTier.Epic, D, E, N);
        var tampered = bundle with { GeometryNodesScriptHashBlake2b = new string('0', 64) };
        WorldSynthesisBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_LookDev_Accepted_Flag_Breaks_Verify()
    {
        var bundle = KurukshetraWorldSynthesizer.Synthesise(JobId, SeedHash("tamper-accept"), WorldScaleTier.Epic, D, E, N);
        var tampered = bundle with { LookDevAccepted = false };
        WorldSynthesisBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Emitted_Script_Hash_Matches_Bundle_Field()
    {
        var bundle = KurukshetraWorldSynthesizer.Synthesise(JobId, SeedHash("script-match"), WorldScaleTier.Epic, D, E, N);
        // Re-emit the script from the published node-graph and confirm hash equality.
        byte[] reEmitted = GeometryNodesScriptEmitter.Emit(bundle with
        {
            // Strip post-emit fields so we hit the same code path the synthesizer used.
            GeometryNodesScriptHashBlake2b = "",
            WorldHashBlake2b = "",
            SignatureHex = "",
        });
        GeometryNodesScriptEmitter.Hash(reEmitted).Should().Be(bundle.GeometryNodesScriptHashBlake2b);
    }
}
