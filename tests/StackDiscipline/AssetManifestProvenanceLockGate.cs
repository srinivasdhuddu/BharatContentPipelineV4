// Bharat Cinema OS · Tier 2.19 · AssetManifestProvenance lock gate.
//
// Pins: content-id determinism, lineage parent vs genesis non-collision,
// nativity-lane range, mint→verify, tamper rejection.
//
// 13 facts. 3 ungated + 10 env-gated under RUN_ASSET_PROVENANCE_LOCK=1.

namespace StackDiscipline.AssetManifestProvenanceLock;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1.Provenance;
using Xunit;

public sealed class AssetManifestProvenanceLockGate
{
    public const string Ns      = "cinema.pae.manifest.provenance.lock";
    public const string EnvFlag = "RUN_ASSET_PROVENANCE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string Hx(byte t) => new string((char)('a' + (t % 6)), 64);

    private static AssetManifestProvenance MintGenesis(int lane = 1)
        => AssetManifestProvenanceSigner.Mint(
            requestHashBlake2b:           Hx(1),
            generationModelIdBlake2b:     Hx(2),
            generationSeedHex:            "DEADBEEF",
            promptCanonicalHashBlake2b:   Hx(3),
            parentAssetRequestHashBlake2b: null,
            nativityLaneOrdinal:          lane,
            d: D, eExp: E, n: N);

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_AMP_1_schema_tag_pinned()
    {
        AssetManifestProvenance.SchemaTag.Should().Be("cinema.pae.manifest.provenance.v1", Reason("schema-drift"));
    }

    [Fact]
    public void G_AMP_2_nativity_range_pinned()
    {
        AssetManifestProvenance.NativityLaneMin.Should().Be(1,  Reason("lane-min-drift"));
        AssetManifestProvenance.NativityLaneMax.Should().Be(17, Reason("lane-max-drift"));
        AssetManifestProvenance.GenesisParentMarker.Should().Be("", Reason("genesis-marker-drift"));
    }

    [Fact]
    public void G_AMP_3_signer_ns_pinned()
    {
        AssetManifestProvenanceSigner.Ns.Should().Be("cinema.pae.manifest.provenance", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_AMP_4_content_id_deterministic()
    {
        if (!Active) return;
        var a = AssetManifestProvenanceSigner.ComputeContentId(Hx(1), "BEEF", Hx(2), Hx(3));
        var b = AssetManifestProvenanceSigner.ComputeContentId(Hx(1), "BEEF", Hx(2), Hx(3));
        a.Should().Be(b, Reason("cid-nondeterministic"));
        a.Length.Should().Be(64, Reason("cid-length-drift"));
    }

    [Fact]
    public void G_AMP_5_content_id_differs_per_seed()
    {
        if (!Active) return;
        var a = AssetManifestProvenanceSigner.ComputeContentId(Hx(1), "AAAA", Hx(2), Hx(3));
        var b = AssetManifestProvenanceSigner.ComputeContentId(Hx(1), "BBBB", Hx(2), Hx(3));
        a.Should().NotBe(b, Reason("cid-collision-on-seed"));
    }

    [Fact]
    public void G_AMP_6_genesis_vs_child_lineage_differ()
    {
        if (!Active) return;
        var genesis = AssetManifestProvenanceSigner.ComputeContentId(Hx(1), "AAAA", Hx(2), "");
        var child   = AssetManifestProvenanceSigner.ComputeContentId(Hx(1), "AAAA", Hx(2), Hx(9));
        genesis.Should().NotBe(child, Reason("lineage-genesis-vs-child-collision"));
    }

    [Fact]
    public void G_AMP_7_mint_then_verify()
    {
        if (!Active) return;
        var r = MintGenesis();
        AssetManifestProvenanceSigner.Verify(r, E, N).Should().BeTrue(Reason("verify-rejected"));
        r.ParentAssetRequestHashBlake2b.Should().Be("", Reason("genesis-parent-not-marker"));
    }

    [Fact]
    public void G_AMP_8_nativity_lane_below_range_throws()
    {
        if (!Active) return;
        Action act = () => MintGenesis(lane: 0);
        act.Should().Throw<InvalidOperationException>(Reason("lane-0-accepted"));
    }

    [Fact]
    public void G_AMP_9_nativity_lane_above_range_throws()
    {
        if (!Active) return;
        Action act = () => MintGenesis(lane: 18);
        act.Should().Throw<InvalidOperationException>(Reason("lane-18-accepted"));
    }

    [Fact]
    public void G_AMP_10_empty_request_hash_throws()
    {
        if (!Active) return;
        Action act = () => AssetManifestProvenanceSigner.Mint(
            requestHashBlake2b:           "",
            generationModelIdBlake2b:     Hx(1),
            generationSeedHex:            "BEEF",
            promptCanonicalHashBlake2b:   Hx(2),
            parentAssetRequestHashBlake2b: null,
            nativityLaneOrdinal:          1,
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>(Reason("empty-request-hash-accepted"));
    }

    [Fact]
    public void G_AMP_11_cid_tamper_breaks_verify()
    {
        if (!Active) return;
        var r   = MintGenesis();
        var bad = r with { ContentIdBlake2b = new string('0', r.ContentIdBlake2b.Length) };
        AssetManifestProvenanceSigner.Verify(bad, E, N).Should().BeFalse(Reason("cid-tamper-accepted"));
    }

    [Fact]
    public void G_AMP_12_lane_tamper_breaks_verify()
    {
        if (!Active) return;
        var r   = MintGenesis(lane: 5);
        var bad = r with { NativityLaneOrdinal = 9 };
        AssetManifestProvenanceSigner.Verify(bad, E, N).Should().BeFalse(Reason("lane-tamper-accepted"));
    }

    [Fact]
    public void G_AMP_13_parent_tamper_breaks_verify()
    {
        if (!Active) return;
        var r   = MintGenesis();
        var bad = r with { ParentAssetRequestHashBlake2b = Hx(9) };
        AssetManifestProvenanceSigner.Verify(bad, E, N).Should().BeFalse(Reason("parent-tamper-accepted"));
    }
}
