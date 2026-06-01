// Bharat Cinema OS · Stage-1 Development · E1.A1 (D1) tests for the
// pHash anti-shipped-fake leak guard.
//
// Filter: --filter "FullyQualifiedName~CinemaOSDev.Guard".

// P-CLEAN S3 (2026-05-30): de-coupled from SharedLibrary.Intelligence.Lab.TierA
// (TierA Lab producers moved to DustForTheCinemaOS). The honest-slice negative
// path now uses a synthetic clean RenderSlice fixture; the guard's behaviour is
// unchanged, the test is no longer POC-coupled.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.Guard;

namespace IntegrationTests.CinemaOSDev.Guard;

[Trait("Phase", "Dev-D1")]
public sealed class PHashAntiLeakGuardTests
{
    // ---- Fixture --------------------------------------------------

    private static MeaningBundle SampleBundle() =>
        new(
            TraceId: new KernelTraceId("DEADBEEFCAFE1234DEADBEEFCAFE1234"),
            FieldHashHex: new string('A', 64),
            SymbolHashHex: new string('B', 64),
            WorldTickHashHex: new string('C', 64),
            TensorHashHex: new string('D', 64),
            BeatHashHex: new string('E', 64),
            MusicHashHex: new string('F', 64),
            Reason: "fusion.meaning.test.sample");

    private static AssetSlice SampleAssets() =>
        new(
            TraceId: new KernelTraceId("DEADBEEFCAFE1234DEADBEEFCAFE1234"),
            ResolvedAssetPaths: ImmutableArray.Create("rig/krishna/v1/rig.blend"),
            ResolutionReasons: ImmutableArray.Create("ok"),
            ResolutionTraceHashHex: new string('1', 64),
            Reason: "asset.test.batch.ok");

    private static RenderSlice WithManifestHex(string hex) =>
        new(
            TraceId: new KernelTraceId("test-trace"),
            Engine: RenderSliceContract.LegalEngine,
            ScriptSource: "hardcoded-fallback",
            CharacterBlends: ImmutableArray<string>.Empty,
            HdriEnv: "test/hdri",
            CyclesShotIndices: ImmutableArray<int>.Empty,
            ManifestJsonHex: hex,
            Reason: "test.synthetic.slice");

    // ---- 1. Honest synthetic slice passes (negative path) --------
    //
    // Pre-P-CLEAN this used `new TierALabProducer().Produce(...)`; the
    // guard's invariant ("non-leak hex must pass Inspect") is preserved by
    // a synthetic clean manifest hex. No POC dependency required.

    [Fact]
    public void Honest_Lab_Slice_Passes_Inspect()
    {
        var slice = WithManifestHex(new string('7', 64));

        // Should NOT throw.
        PHashAntiLeakGuard.Inspect(slice);
    }

    // ---- 2. Shipped-fake sentinel ⇒ throws (positive path) --------

    [Fact]
    public void Shipped_Fake_Sentinel_Throws_Loudly()
    {
        var leak = WithManifestHex(
            FakeRenderSliceProducer.ShippedFakeSentinelHex +
            new string('0', 64));

        var ex = Assert.Throws<InvalidOperationException>(
            () => PHashAntiLeakGuard.Inspect(leak));
        Assert.Contains("leak.shipped-fake", ex.Message);
        Assert.Contains(PHashAntiLeakGuard.Ns, ex.Message);
    }

    // ---- 3. Frozen sentinel ⇒ throws -------------------------------

    [Fact]
    public void Frozen_Sentinel_Throws_Loudly()
    {
        var leak = WithManifestHex(
            CinemaFusionOrchestrator.FrozenSentinelHex);

        var ex = Assert.Throws<InvalidOperationException>(
            () => PHashAntiLeakGuard.Inspect(leak));
        Assert.Contains("leak.frozen-sentinel", ex.Message);
    }

    // ---- 4. TryInspect returns false + reason on shipped-fake -----

    [Fact]
    public void TryInspect_Returns_False_With_Reason_On_Fake_Leak()
    {
        var leak = WithManifestHex(
            FakeRenderSliceProducer.ShippedFakeSentinelHex);

        Assert.False(PHashAntiLeakGuard.TryInspect(leak, out var r));
        Assert.Contains("leak.shipped-fake", r);
    }

    // ---- 5. TryInspect returns true + ok-reason on honest hex ----

    [Fact]
    public void TryInspect_Returns_True_With_Ok_Reason_On_Honest_Hex()
    {
        var honest = WithManifestHex(new string('7', 64));

        Assert.True(PHashAntiLeakGuard.TryInspect(honest, out var r));
        Assert.StartsWith(PHashAntiLeakGuard.Ns + ".ok.", r);
    }

    // ---- 6. F4 fake producer output is rejected by the guard ------
    //         (this is the exact guarantee the lab plan promised).

    [Fact]
    public void F4_FakeProducer_Output_Is_Rejected_By_Guard()
    {
        var fake = new FakeRenderSliceProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");

        var ex = Assert.Throws<InvalidOperationException>(
            () => PHashAntiLeakGuard.Inspect(fake));
        Assert.Contains("leak.shipped-fake", ex.Message);
    }
}
