// Bharat Cinema OS · Fusion F1 tests — CinemaFusionBundle records +
// canonical JSON + Blake2b + RSA sign/verify.
//
// Pure-static. Ns "cinema.fusion.bundle". Fixed UTC fixture (charter
// #10). Sign/verify uses the fixture triple D=2753, E=17, N=3233.
// Test filter target: --filter "FullyQualifiedName~CinemaOSFusion.Records".
//
// Gate per lock plan: ≥ 8 tests, all green.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;

namespace IntegrationTests.CinemaOSFusion.Records;

[Trait("Phase", "Master-F1")]
public sealed class CinemaFusionRecordsTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    // ---- Helpers ------------------------------------------------------

    private static CinemaFusionBundle BuildBundle(
        string traceSeed = "trace-seed-1",
        string seed = "seed-1",
        bool frozen = false,
        string cogHash = "AA11",
        string verdictHash = "BB22")
    {
        var trace = CinemaFusionBundleOps.NewTraceId(
            "job-1", "stage-fusion", traceSeed);

        var meaning = new MeaningBundle(
            TraceId: trace,
            FieldHashHex: "F1FE1D",
            SymbolHashHex: "F1FA60",
            WorldTickHashHex: "F1F11C",
            TensorHashHex: "F1FE11",
            BeatHashHex: "F1FBEA",
            MusicHashHex: "F1FA0C",
            Reason:
                $"cinema.fusion.bundle.meaning.trace={trace.Value}");

        var assets = new AssetSlice(
            TraceId: trace,
            ResolvedAssetPaths: ImmutableArray.Create(
                "rigs/krishna.blend", "rigs/arjuna.blend",
                "hdris/kurukshetra-dawn.hdr"),
            ResolutionReasons: ImmutableArray.Create(
                "asset.librarian.hit.rigs/krishna.blend",
                "asset.librarian.hit.rigs/arjuna.blend",
                "asset.librarian.hit.hdris/kurukshetra-dawn.hdr"),
            ResolutionTraceHashHex: "A55E70",
            Reason:
                $"cinema.fusion.bundle.assets.trace={trace.Value}");

        var render = new RenderSlice(
            TraceId: trace,
            Engine: "EEVEE-Next-xvfb",
            ScriptSource: "gpt-5.2-chat",
            CharacterBlends: ImmutableArray.Create(
                "rigs/krishna.blend", "rigs/arjuna.blend"),
            HdriEnv: "hdris/kurukshetra-dawn.hdr",
            CyclesShotIndices: ImmutableArray.Create(0),
            ManifestJsonHex: "ABCDEF12",
            Reason:
                $"cinema.fusion.bundle.render.trace={trace.Value}");

        var reflect = new ReflectSlice(
            TraceId: trace,
            VerdictHashHex: verdictHash,
            CognitiveBundleHashHex: cogHash,
            CacheKeyHex: "CACE",
            PrivacyFrozen: frozen,
            OverallResonance: frozen ? double.NaN : 0.7421,
            Reason:
                $"cinema.fusion.bundle.reflect.trace={trace.Value}." +
                $"frozen={frozen}");

        return new CinemaFusionBundle(
            TimestampUtc: FixedUtc,
            TraceId: trace,
            Seed: seed,
            Meaning: meaning,
            Assets: assets,
            Render: render,
            Reflect: reflect,
            PrivacyFrozen: frozen,
            Reason:
                $"cinema.fusion.bundle.run.trace={trace.Value}." +
                $"seed={seed}.frozen={frozen}");
    }

    // ---- 1. KernelTraceId equality is structural ----------------------

    [Fact]
    public void KernelTraceId_Equality_Is_Structural()
    {
        var a = new KernelTraceId("ABCDEF");
        var b = new KernelTraceId("ABCDEF");
        var c = new KernelTraceId("AAAAAA");

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    // ---- 2. Trace id is deterministic from (jobId, stageId, seed) -----

    [Fact]
    public void NewTraceId_Is_Deterministic_And_Sensitive()
    {
        var t1 = CinemaFusionBundleOps.NewTraceId("j1", "s1", "seed");
        var t2 = CinemaFusionBundleOps.NewTraceId("j1", "s1", "seed");
        var t3 = CinemaFusionBundleOps.NewTraceId("j1", "s1", "seed-2");
        var t4 = CinemaFusionBundleOps.NewTraceId("j1", "s2", "seed");

        Assert.Equal(t1, t2);
        Assert.NotEqual(t1, t3);
        Assert.NotEqual(t1, t4);
        Assert.Equal(32, t1.Value.Length); // 16 bytes → 32 hex chars
    }

    // ---- 3. Canonical JSON is byte-equal across runs ------------------

    [Fact]
    public void CanonicalJson_Is_Byte_Equal_Across_Runs()
    {
        var b1 = BuildBundle();
        var b2 = BuildBundle();

        var j1 = CinemaFusionBundleOps.CanonicalJson(b1);
        var j2 = CinemaFusionBundleOps.CanonicalJson(b2);

        Assert.Equal(j1, j2);
    }

    // ---- 4. Blake2b is stable for same bundle -------------------------

    [Fact]
    public void Blake2bHex_Is_Stable_For_Same_Bundle()
    {
        var b1 = BuildBundle();
        var b2 = BuildBundle();

        Assert.Equal(
            CinemaFusionBundleOps.Blake2bHex(b1),
            CinemaFusionBundleOps.Blake2bHex(b2));
    }

    // ---- 5. Blake2b changes when the trace seed changes ---------------

    [Fact]
    public void Blake2bHex_Changes_When_Trace_Changes()
    {
        var b1 = BuildBundle(traceSeed: "trace-A");
        var b2 = BuildBundle(traceSeed: "trace-B");

        Assert.NotEqual(
            CinemaFusionBundleOps.Blake2bHex(b1),
            CinemaFusionBundleOps.Blake2bHex(b2));
    }

    // ---- 6. Blake2b changes when CIL #5 cognitive hash changes --------

    [Fact]
    public void Blake2bHex_Changes_When_CognitiveBundleHash_Changes()
    {
        var b1 = BuildBundle(cogHash: "AA11");
        var b2 = BuildBundle(cogHash: "FF99");

        Assert.NotEqual(
            CinemaFusionBundleOps.Blake2bHex(b1),
            CinemaFusionBundleOps.Blake2bHex(b2));
    }

    // ---- 7. Sign/Verify round-trip on fixture triple ------------------

    [Fact]
    public void SignHex_VerifyHex_RoundTrip_With_Fixture_Triple()
    {
        var bundle = BuildBundle();

        var sig = CinemaFusionBundleOps.SignHex(bundle, D, N);
        var ok = CinemaFusionBundleOps.VerifyHex(bundle, sig, E, N);

        Assert.True(ok);
        Assert.False(string.IsNullOrEmpty(sig));
    }

    // ---- 8. Verify fails on empty signature ---------------------------

    [Fact]
    public void VerifyHex_Fails_On_Empty_Signature()
    {
        var bundle = BuildBundle();

        Assert.False(
            CinemaFusionBundleOps.VerifyHex(bundle, "", E, N));
        Assert.False(
            CinemaFusionBundleOps.VerifyHex(bundle, null!, E, N));
    }

    // ---- 9. Verify fails when bundle is tampered ----------------------

    [Fact]
    public void VerifyHex_Fails_When_Bundle_Is_Tampered()
    {
        var original = BuildBundle();
        var sig = CinemaFusionBundleOps.SignHex(original, D, N);

        // Tamper with the cognitive-bundle hash (CIL #5 surface).
        var tampered = original with
        {
            Reflect = original.Reflect with
            {
                CognitiveBundleHashHex = "DEADBEEF",
            },
        };

        Assert.False(
            CinemaFusionBundleOps.VerifyHex(tampered, sig, E, N));
    }

    // ---- 10. Seal → VerifyVerdict round-trip --------------------------

    [Fact]
    public void Seal_And_VerifyVerdict_RoundTrip()
    {
        var bundle = BuildBundle();
        var verdict = CinemaFusionBundleOps.Seal(bundle, D, N);

        Assert.False(string.IsNullOrEmpty(verdict.CanonicalHashHex));
        Assert.False(string.IsNullOrEmpty(verdict.SignatureHex));
        Assert.Contains(
            CinemaFusionBundleOps.Ns, verdict.Reason);

        Assert.True(
            CinemaFusionBundleOps.VerifyVerdict(verdict, E, N));
    }

    // ---- 11. VerifyVerdict fails when bundle is swapped post-seal -----

    [Fact]
    public void VerifyVerdict_Fails_When_Bundle_Is_Tampered_After_Seal()
    {
        var bundle = BuildBundle();
        var verdict = CinemaFusionBundleOps.Seal(bundle, D, N);

        var tamperedBundle = bundle with
        {
            Seed = "seed-2-mutated",
        };
        var tamperedVerdict = verdict with { Bundle = tamperedBundle };

        Assert.False(
            CinemaFusionBundleOps.VerifyVerdict(tamperedVerdict, E, N));
    }

    // ---- 12. Frozen bundle still hashes + signs + verifies ------------

    [Fact]
    public void Frozen_Bundle_Still_Hashes_And_Verifies()
    {
        var bundle = BuildBundle(frozen: true);

        // PrivacyFrozen propagates to OverallResonance=NaN; canonical
        // JSON must accept named floats (charter #9 + CIL #4).
        Assert.True(bundle.PrivacyFrozen);
        Assert.True(double.IsNaN(bundle.Reflect.OverallResonance));

        var verdict = CinemaFusionBundleOps.Seal(bundle, D, N);
        Assert.True(
            CinemaFusionBundleOps.VerifyVerdict(verdict, E, N));
    }

    // ---- 13. Ns is echoed in helper reasons ---------------------------

    [Fact]
    public void Seal_Reason_Echoes_Ns_cinema_fusion_bundle()
    {
        Assert.Equal("cinema.fusion.bundle", CinemaFusionBundleOps.Ns);

        var bundle = BuildBundle();
        var verdict = CinemaFusionBundleOps.Seal(bundle, D, N);

        Assert.Contains("cinema.fusion.bundle", verdict.Reason);
        Assert.Contains(bundle.TraceId.Value, verdict.Reason);
    }
}
