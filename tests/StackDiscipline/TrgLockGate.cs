// Bharat Cinema OS · N14 sub-step N14.8 · TrgLockGate.
//
// 12 facts G-N14-1..G-N14-12. Env RUN_N14_LOCK=1.
// RSA D=2753, E=17, N=3233. Family audit
// cinema.trg|composition-violation.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Trg.V1.Graph;
using Xunit;

namespace StackDiscipline.N14;

public sealed class TrgLockGate
{
    private const string EnvFlag = "RUN_N14_LOCK";
    private const string Ns      = "n14.trg.composition.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private const string CompId = "comp-firstmovie-s01";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Hex64(char c) => new string(c, 64);

    private static TileInputBundle SignedBundle(int tx, int ty, char geoChar)
    {
        var raw = TileInputBundleSigner.Assemble(
            compositionId:             CompId,
            tileX:                     tx,
            tileY:                     ty,
            geometrySliceHashBlake2b:  Hex64(geoChar),
            lightingSliceHashBlake2b:  Hex64('B'),
            characterSliceHashBlake2b: Hex64('C'),
            seed:                      4242L,
            tier:                      2);
        return TileInputBundleSigner.Sign(raw, D, E, N);
    }

    private static TrgTileSlice SignedSliceFor(TileInputBundle bundle)
    {
        var raw = TrgTileSliceSigner.Assemble(
            compositionId:          bundle.CompositionId,
            tileX:                  bundle.TileX,
            tileY:                  bundle.TileY,
            inputBundleHashBlake2b: bundle.BundleHashBlake2b,
            sampleByteCount:        4096,
            reasonTraceCsv:         $"trg-tile={bundle.TileX},{bundle.TileY};trg-tier=2");
        return TrgTileSliceSigner.Sign(raw, D, E, N);
    }

    // ---- G-N14-1 (ungated) pins -----------------------------------------

    [Fact]
    public void G_N14_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N14_LOCK");
        Ns.Should().Be("n14.trg.composition.lock");
        TileInputBundle.SchemaTag.Should().Be("cinema.trg.bundle.v1");
        TrgTileSlice.SchemaTag.Should().Be("cinema.trg.slice.v1");
        TrgCompositionMerkle.SchemaTag.Should().Be("cinema.trg.merkle.v1");
        TrgRefusalRecord.SchemaTag.Should().Be("cinema.trg.refusal.v1");
        TileInputBundleSigner.Ns.Should().Be("cinema.trg.bundle");
        TrgTileSliceSigner.Ns.Should().Be("cinema.trg.slice");
        TrgCompositionMerkleSigner.Ns.Should().Be("cinema.trg.merkle");
        TrgRefusalRecordSigner.Ns.Should().Be("cinema.trg.refusal");
        TrgTileCache.Ns.Should().Be("cinema.trg.cache");
        TrgScheduler.Ns.Should().Be("cinema.trg.scheduler");
        TrgGate.Ns.Should().Be("cinema.trg.gate");
        TrgGate.FamilyNs.Should().Be("cinema.trg");
        TrgGate.AuditDetail.Should().Be("composition-violation");
        TileInputBundle.MaxTileCoord.Should().Be(65535);
        TileInputBundle.MinTier.Should().Be(0);
        TileInputBundle.MaxTier.Should().Be(5);
    }

    // ---- G-N14-2 TileInputBundle roundtrip -----------------------------

    [Fact]
    public void G_N14_2_tile_input_bundle_roundtrip()
    {
        if (!Active) return;
        var b = SignedBundle(0, 0, 'A');
        TileInputBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.BundleHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N14-3 TrgTileSlice roundtrip --------------------------------

    [Fact]
    public void G_N14_3_tile_slice_roundtrip()
    {
        if (!Active) return;
        var b = SignedBundle(1, 0, 'A');
        var s = SignedSliceFor(b);
        TrgTileSliceSigner.Verify(s, E, N).Should().BeTrue();
        s.SliceHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N14-4 TrgCompositionMerkle Assemble + roundtrip -------------

    [Fact]
    public void G_N14_4_composition_merkle_assemble_roundtrip()
    {
        if (!Active) return;
        var bundles = new List<TileInputBundle>
        {
            SignedBundle(0, 0, 'A'),
            SignedBundle(1, 0, 'A'),
            SignedBundle(0, 1, 'A'),
            SignedBundle(1, 1, 'A'),
        };
        var raw    = TrgCompositionMerkleSigner.Assemble(CompId, bundles);
        var signed = TrgCompositionMerkleSigner.Sign(raw, D, E, N);
        TrgCompositionMerkleSigner.Verify(signed, E, N).Should().BeTrue();
        signed.TileCount.Should().Be(4);
        // Ordered by (TileY, TileX) ascending → first row is "0:0:..."
        signed.TilesCsv.Should().StartWith("0:0:");
    }

    // ---- G-N14-5 TrgRefusalRecord roundtrip ----------------------------

    [Fact]
    public void G_N14_5_refusal_record_roundtrip()
    {
        if (!Active) return;
        var raw    = TrgRefusalRecordSigner.Assemble(CompId, 3, 4, "bundle-unsigned");
        var signed = TrgRefusalRecordSigner.Sign(raw, D, E, N);
        TrgRefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N14-6 G-TRG1 cache determinism (idempotent Put) -------------

    [Fact]
    public void G_N14_6_trg1_cache_determinism()
    {
        if (!Active) return;
        var b     = SignedBundle(2, 2, 'A');
        var s1    = SignedSliceFor(b);
        var s2    = SignedSliceFor(b);
        s1.SliceHashBlake2b.Should().Be(s2.SliceHashBlake2b);
        s1.SignatureHex   .Should().Be(s2.SignatureHex);

        var cache = new TrgTileCache();
        cache.Put(s1);
        cache.Put(s2);              // idempotent — must not throw
        cache.Count.Should().Be(1);

        cache.TryGet(b.BundleHashBlake2b, out var hit).Should().BeTrue();
        hit!.SliceHashBlake2b.Should().Be(s1.SliceHashBlake2b);
        hit !.SignatureHex   .Should().Be(s1.SignatureHex);
    }

    // ---- G-N14-7 G-TRG2 Merkle roll-up invariance ----------------------

    [Fact]
    public void G_N14_7_trg2_merkle_roll_up_invariance()
    {
        if (!Active) return;
        var a = SignedBundle(0, 0, 'A');
        var b = SignedBundle(1, 0, 'A');
        var c = SignedBundle(0, 1, 'A');
        var d = SignedBundle(1, 1, 'A');

        var forward  = TrgCompositionMerkleSigner.Sign(
                          TrgCompositionMerkleSigner.Assemble(CompId, new List<TileInputBundle> { a, b, c, d }),
                          D, E, N);
        var reversed = TrgCompositionMerkleSigner.Sign(
                          TrgCompositionMerkleSigner.Assemble(CompId, new List<TileInputBundle> { d, c, b, a }),
                          D, E, N);

        forward.CompositionHashBlake2b.Should().Be(reversed.CompositionHashBlake2b);
        forward.TilesCsv             .Should().Be(reversed.TilesCsv);
        forward.SignatureHex         .Should().Be(reversed.SignatureHex);
    }

    // ---- G-N14-8 G-TRG3 iteration: 1 dirty + 3 cache hits --------------

    [Fact]
    public void G_N14_8_trg3_iteration_one_dirty_three_hits()
    {
        if (!Active) return;
        var a = SignedBundle(0, 0, 'A');
        var b = SignedBundle(1, 0, 'A');
        var c = SignedBundle(0, 1, 'A');
        var d = SignedBundle(1, 1, 'A');

        var cache = new TrgTileCache();
        cache.Put(SignedSliceFor(a));
        cache.Put(SignedSliceFor(b));
        cache.Put(SignedSliceFor(c));
        cache.Put(SignedSliceFor(d));

        // Next iteration: a's geometry slice changes.
        var aPrime = SignedBundle(0, 0, 'Z');
        aPrime.BundleHashBlake2b.Should().NotBe(a.BundleHashBlake2b);

        var (dirty, hits) = TrgScheduler.Plan(
            new List<TileInputBundle> { aPrime, b, c, d }, cache);

        dirty.Count.Should().Be(1);
        hits .Count.Should().Be(3);
        dirty[0].BundleHashBlake2b.Should().Be(aPrime.BundleHashBlake2b);
    }

    // ---- G-N14-9 G-TRG4 tamper cached slice ----------------------------

    [Fact]
    public void G_N14_9_trg4_tamper_cached_slice_refuses()
    {
        if (!Active) return;
        var b = SignedBundle(3, 3, 'A');
        var s = SignedSliceFor(b);

        // Mutate ReasonTraceCsv WITHOUT re-signing → verify must fail.
        var tampered = s with { ReasonTraceCsv = "trg-tile=999,999;trg-tier=2" };
        TrgTileSliceSigner.Verify(tampered, E, N).Should().BeFalse();

        Action act = () => TrgGate.ValidateSlice(tampered, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.trg|composition-violation");
    }

    // ---- G-N14-10 bundle refusals --------------------------------------

    [Fact]
    public void G_N14_10_bundle_refusals()
    {
        if (!Active) return;
        Action a1 = () => TileInputBundleSigner.Assemble("",       0,     0, Hex64('A'), Hex64('B'), Hex64('C'), 1L, 2);
        Action a2 = () => TileInputBundleSigner.Assemble(CompId, 65536,   0, Hex64('A'), Hex64('B'), Hex64('C'), 1L, 2);
        Action a3 = () => TileInputBundleSigner.Assemble(CompId,    0,    0, Hex64('A'), Hex64('B'), Hex64('C'), 1L, 6);
        Action a4 = () => TileInputBundleSigner.Assemble(CompId,    0,    0, "",         Hex64('B'), Hex64('C'), 1L, 2);
        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.trg.bundle|composition-id-empty");
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.trg.bundle|tile-x-out-of-range");
        a3.Should().Throw<InvalidOperationException>().WithMessage("cinema.trg.bundle|tier-out-of-range");
        a4.Should().Throw<InvalidOperationException>().WithMessage("cinema.trg.bundle|geometry-slice-hash-empty");
    }

    // ---- G-N14-11 gate refuses tampered merkle -------------------------

    [Fact]
    public void G_N14_11_gate_refuses_tampered_merkle()
    {
        if (!Active) return;
        var bundles = new List<TileInputBundle>
        {
            SignedBundle(0, 0, 'A'),
            SignedBundle(1, 0, 'A'),
            SignedBundle(0, 1, 'A'),
            SignedBundle(1, 1, 'A'),
        };
        var signed = TrgCompositionMerkleSigner.Sign(
            TrgCompositionMerkleSigner.Assemble(CompId, bundles), D, E, N);

        // Mutate first row's bundleHash inside csv (replace first row's
        // hash suffix), clear hash+sig, re-sign → merkle.Verify is true
        // but rebuilt TilesCsv from bundles diverges.
        var tamperedCsv = signed.TilesCsv.Replace(bundles[0].BundleHashBlake2b,
                                                  new string('0', 64),
                                                  StringComparison.Ordinal);
        tamperedCsv.Should().NotBe(signed.TilesCsv);
        var mutated  = signed with
        {
            TilesCsv               = tamperedCsv,
            CompositionHashBlake2b = "",
            SignatureHex           = "",
        };
        var resigned = TrgCompositionMerkleSigner.Sign(mutated, D, E, N);
        TrgCompositionMerkleSigner.Verify(resigned, E, N).Should().BeTrue();

        Action act = () => TrgGate.Validate(resigned, bundles, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.trg|composition-violation");
    }

    // ---- G-N14-12 (ungated) Charter Rule 13 ----------------------------

    [Fact]
    public void G_N14_12_charter_rule_13_no_forbidden_substrings()
    {
        var types = new[]
        {
            typeof(TileInputBundle),
            typeof(TrgTileSlice),
            typeof(TrgCompositionMerkle),
            typeof(TrgRefusalRecord),
        };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("video", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("frame", $"on {t.Name}.{prop.Name}");
        }
    }
}
