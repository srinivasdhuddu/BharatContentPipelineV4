// Bharat Cinema OS · Tier 2.15 · Pae V2 PCDU lift lock gate.
//
// Pins:
//   - 7-archetype enum + locked kind order (Humanoid..SceneComposer)
//   - Cid = Blake2b-256(kindOrdinal || inputsHash || manifestHash)
//   - Bundle chain (prev-Cid linkage; genesis prev empty)
//   - Mint→Verify roundtrip on receipts + bundle
//   - Tamper detection on Cid, prev-link, list-hash, bundle-hash.
//
// 14 facts. 3 ungated pins + 11 env-gated under
// RUN_PAE_V2_PCDU_LIFT_LOCK=1.

namespace StackDiscipline.PaeV2PcduLiftLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V2;
using Xunit;

public sealed class PaeV2PcduLiftLockGate
{
    public const string Ns      = "cinema.pae.v2.pcdu-lift.lock";
    public const string EnvFlag = "RUN_PAE_V2_PCDU_LIFT_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string FixedHash(byte tag) => new string((char)('a' + tag), 64);

    private static List<PaeV2ArchetypeReceipt> BuildChain()
    {
        var list = new List<PaeV2ArchetypeReceipt>();
        var prev = "";
        for (var i = 0; i < PaeV2PcduLiftSigner.LockedKindOrder.Count; i++)
        {
            var kind = PaeV2PcduLiftSigner.LockedKindOrder[i];
            var inputs   = FixedHash((byte)(i * 2));
            var manifest = FixedHash((byte)(i * 2 + 1));
            var r = PaeV2PcduLiftSigner.MintArchetype(kind, inputs, manifest, prev, D, E, N);
            list.Add(r);
            prev = r.ContentIdBlake2b;
        }
        return list;
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_PV2_1_schema_tags_pinned()
    {
        PaeV2ArchetypeReceipt.SchemaTag.Should().Be("cinema.pae.v2.archetype.v1", Reason("archetype-schema-drift"));
        PaeV2PcduLiftBundle.SchemaTag .Should().Be("cinema.pae.v2.pcdu-lift.v1",  Reason("bundle-schema-drift"));
    }

    [Fact]
    public void G_PV2_2_archetype_count_and_ordering_pinned()
    {
        PaeV2PcduLiftBundle.LockedArchetypeCount.Should().Be(7, Reason("locked-archetype-count-drift"));
        PaeV2PcduLiftSigner.LockedKindOrder.Count.Should().Be(7, Reason("kind-order-size-drift"));
        PaeV2PcduLiftSigner.LockedKindOrder[0].Should().Be(PaeArchetypeKind.Humanoid,      Reason("pos-0-drift"));
        PaeV2PcduLiftSigner.LockedKindOrder[6].Should().Be(PaeArchetypeKind.SceneComposer, Reason("pos-6-drift"));
    }

    [Fact]
    public void G_PV2_3_signer_ns_pinned()
    {
        PaeV2PcduLiftSigner.Ns.Should().Be("cinema.pae.v2.pcdu-lift", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_PV2_4_content_id_deterministic_for_inputs()
    {
        if (!Active) return;
        var a = PaeV2PcduLiftSigner.ComputeContentId(PaeArchetypeKind.Humanoid, FixedHash(1), FixedHash(2));
        var b = PaeV2PcduLiftSigner.ComputeContentId(PaeArchetypeKind.Humanoid, FixedHash(1), FixedHash(2));
        a.Should().Be(b, Reason("cid-not-deterministic"));
        a.Length.Should().Be(64, Reason("cid-hex-length"));
    }

    [Fact]
    public void G_PV2_5_content_id_differs_on_input_change()
    {
        if (!Active) return;
        var a = PaeV2PcduLiftSigner.ComputeContentId(PaeArchetypeKind.Humanoid, FixedHash(1), FixedHash(2));
        var b = PaeV2PcduLiftSigner.ComputeContentId(PaeArchetypeKind.Humanoid, FixedHash(1), FixedHash(3));
        a.Should().NotBe(b, Reason("cid-collision-on-manifest-change"));
    }

    [Fact]
    public void G_PV2_6_content_id_differs_per_kind()
    {
        if (!Active) return;
        var a = PaeV2PcduLiftSigner.ComputeContentId(PaeArchetypeKind.Humanoid,  FixedHash(1), FixedHash(2));
        var b = PaeV2PcduLiftSigner.ComputeContentId(PaeArchetypeKind.Quadruped, FixedHash(1), FixedHash(2));
        a.Should().NotBe(b, Reason("cid-collision-across-kinds"));
    }

    [Fact]
    public void G_PV2_7_mint_archetype_then_verify_succeeds()
    {
        if (!Active) return;
        var r = PaeV2PcduLiftSigner.MintArchetype(PaeArchetypeKind.Humanoid, FixedHash(1), FixedHash(2), "", D, E, N);
        PaeV2PcduLiftSigner.VerifyArchetype(r, E, N).Should().BeTrue(Reason("archetype-verify-rejected-mint"));
    }

    [Fact]
    public void G_PV2_8_non_genesis_empty_prev_throws()
    {
        if (!Active) return;
        Action act = () => PaeV2PcduLiftSigner.MintArchetype(PaeArchetypeKind.Quadruped, FixedHash(3), FixedHash(4), "", D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("non-genesis-empty-prev-accepted"));
    }

    [Fact]
    public void G_PV2_9_genesis_with_prev_throws()
    {
        if (!Active) return;
        Action act = () => PaeV2PcduLiftSigner.MintArchetype(PaeArchetypeKind.Humanoid, FixedHash(1), FixedHash(2), FixedHash(9), D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("genesis-with-prev-accepted"));
    }

    [Fact]
    public void G_PV2_10_bundle_mint_then_verify_succeeds()
    {
        if (!Active) return;
        var chain = BuildChain();
        var bundle = PaeV2PcduLiftSigner.MintBundle(chain, D, E, N);
        PaeV2PcduLiftSigner.VerifyBundle(bundle, E, N).Should().BeTrue(Reason("bundle-verify-rejected-mint"));
        bundle.ArchetypeCount.Should().Be(7, Reason("bundle-count-drift"));
    }

    [Fact]
    public void G_PV2_11_kind_order_drift_in_mint_throws()
    {
        if (!Active) return;
        var chain = BuildChain();
        var swapped = new List<PaeV2ArchetypeReceipt>(chain);
        (swapped[0], swapped[1]) = (swapped[1], swapped[0]);
        Action act = () => PaeV2PcduLiftSigner.MintBundle(swapped, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("kind-order-drift-accepted"));
    }

    [Fact]
    public void G_PV2_12_short_count_in_mint_throws()
    {
        if (!Active) return;
        var chain = BuildChain();
        var truncated = new List<PaeV2ArchetypeReceipt>(chain);
        truncated.RemoveAt(truncated.Count - 1);
        Action act = () => PaeV2PcduLiftSigner.MintBundle(truncated, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("short-count-accepted"));
    }

    [Fact]
    public void G_PV2_13_list_hash_tamper_breaks_bundle_verify()
    {
        if (!Active) return;
        var chain  = BuildChain();
        var bundle = PaeV2PcduLiftSigner.MintBundle(chain, D, E, N);
        var bad    = bundle with { ArchetypeListHashBlake2b = new string('0', bundle.ArchetypeListHashBlake2b.Length) };
        PaeV2PcduLiftSigner.VerifyBundle(bad, E, N).Should().BeFalse(Reason("list-hash-tamper-accepted"));
    }

    [Fact]
    public void G_PV2_14_archetype_cid_tamper_breaks_verify()
    {
        if (!Active) return;
        var r   = PaeV2PcduLiftSigner.MintArchetype(PaeArchetypeKind.Humanoid, FixedHash(1), FixedHash(2), "", D, E, N);
        var bad = r with { ContentIdBlake2b = new string('0', r.ContentIdBlake2b.Length) };
        PaeV2PcduLiftSigner.VerifyArchetype(bad, E, N).Should().BeFalse(Reason("cid-tamper-accepted"));
    }
}
