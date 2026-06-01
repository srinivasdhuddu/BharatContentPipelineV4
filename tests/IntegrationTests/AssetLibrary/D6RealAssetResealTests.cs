// Bharat Cinema OS · E6.A6 — D6.real asset reseal (E6 closure).
//
// Closes Epic E6. Proves that the two signed layers compose:
//   • Asset import receipt (A3 ledger signer + A4 ingest pipeline)
//   • Self-Cert receipt (E0.5.S6 sidecar)
// over the real samples/tier-a/t02_devotional.mp4 fixture, and that
// tampering EITHER layer breaks the combined chain truthfully.
//
// Charter §12: live ffmpeg extraction stays behind RUN_SELFCERT_VIDEO_LIVE=1.
// We synthesize the frozen-gradient stats here; the t02_devotional.mp4
// procedural placeholder fails motionEnergy with frozen-gradient-rejected
// exactly as D6 demonstrated.

using System;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Ingest;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;
using SharedLibrary.Intelligence.Lab.SelfCert;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A6")]
public sealed class D6RealAssetResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? AppContext.BaseDirectory;
    }

    private static string D6FixturePath()
        => Path.Combine(FindRepoRoot(), "samples", "tier-a", "t02_devotional.mp4");

    private static AssetSearchSpec Spec() => new(
        Kind: AssetKind3D.RefPlate,
        Bcp47: "hi-IN",
        Name: "t02_devotional",
        StyleHash: null,
        RequiredCues: ImmutableArray<string>.Empty,
        HardBlockedCues: ImmutableArray<string>.Empty);

    private static AssetCandidate Candidate() => new(
        AssetId: Guid.NewGuid(),
        Kind: AssetKind3D.RefPlate,
        Name: "t02_devotional",
        Bcp47: "hi-IN",
        NativityFamilyPath: "universal/indic/indo-aryan/hi-IN",
        CulturalCues: ImmutableArray<string>.Empty,
        Revision: 1,
        StyleHash: "default",
        RelativePath: "refplate/t02_devotional/v1/t02_devotional.mp4");

    private static VideoFrameStats FrozenGradientStats() => new(
        FrameCount: 90,
        DurationSeconds: 3.0,
        MeanPixelDelta: 0.0,
        MaxFrozenRunFraction: 0.05,
        SceneCutCount: 0,
        MeanLuma: 0.5,
        FaceFrameCount: 0);

    private static ImmutableArray<SelfCertVerdict> BuildPerAxis()
    {
        var video = VideoQualityProbe.Analyze(FrozenGradientStats(), VideoQualityThresholds.Default);
        var audio = ImmutableArray.Create(
            new SelfCertVerdict(SelfCertAxis.AudioLufs,         double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.assets.real.d6|axis=audio.lufs|no-extractor"),
            new SelfCertVerdict(SelfCertAxis.AudioTruePeak,     double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.assets.real.d6|axis=audio.truePeak|no-extractor"),
            new SelfCertVerdict(SelfCertAxis.AudioSilenceRatio, double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.assets.real.d6|axis=audio.silenceRatio|no-extractor"),
            new SelfCertVerdict(SelfCertAxis.AudioVoiceVsMusic, double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.assets.real.d6|axis=audio.voiceVsMusic|no-extractor"));
        var narrative = NarrativeQualityProbe.Analyze(
            new NarrativeFrameStats(double.NaN, double.NaN, double.NaN, double.NaN),
            NarrativeQualityThresholds.Default);
        return video.AddRange(audio).AddRange(narrative);
    }

    private static ResolutionTrace SyntheticResolvedTrace(AssetCandidate cand)
    {
        var spec = Spec();
        var entry = new ResolutionTraceEntry.Resolved(spec, cand, 80, 0, "cinema.assets.real.d6|test-resolve");
        return new ResolutionTrace(
            Entries: ImmutableArray.Create<ResolutionTraceEntry>(entry),
            ResolvedCount: 1,
            GeneratedCount: 0,
            BlockedCount: 0,
            FactoryRefusedCount: 0,
            Reason: "cinema.assets.real.d6|test-trace");
    }

    private static string CopyFixtureToTemp()
    {
        var src = D6FixturePath();
        Assert.True(File.Exists(src), $"D6 fixture missing at {src}");
        var dst = Path.Combine(Path.GetTempPath(), $"d6real-{Guid.NewGuid():N}.mp4");
        File.Copy(src, dst, overwrite: true);
        return dst;
    }

    private static void Cleanup(string mp4)
    {
        try { if (File.Exists(mp4)) File.Delete(mp4); } catch { }
        try { var s1 = mp4 + AssetIngestPipeline.SidecarSuffix; if (File.Exists(s1)) File.Delete(s1); } catch { }
        try { var s2 = SelfCertReceiptSidecar.SidecarPath(mp4); if (File.Exists(s2)) File.Delete(s2); } catch { }
    }

    // -- 1. Honest-resolve: no asset sidecar → gate passes through --
    [Fact]
    public void NoSidecar_BackwardCompat_ResolvedPassesThrough()
    {
        var cand = Candidate();
        var trace = SyntheticResolvedTrace(cand);
        var gated = LedgerVerifiedAssetGate.Apply(trace, _ => null, E, N);
        gated.ResolvedCount.Should().Be(1);
        gated.BlockedCount.Should().Be(0);
        gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Resolved>();
    }

    // -- 2. Composed valid chain: both signed layers compose --
    [Fact]
    public void ComposedChain_AssetLedger_Plus_SelfCert_BothVerify()
    {
        var mp4 = CopyFixtureToTemp();
        try
        {
            // Layer 1: asset ingest signs sidecar.
            AssetIngestPipeline.Ingest(mp4, AssetKind3D.RefPlate, "src://samples/tier-a/t02_devotional.mp4", "CC0-1.0", D, E, N);
            File.Exists(mp4 + AssetIngestPipeline.SidecarSuffix).Should().BeTrue();

            // Layer 1 gate verdict.
            var cand = Candidate();
            var trace = SyntheticResolvedTrace(cand);
            var gated = LedgerVerifiedAssetGate.Apply(trace, _ => mp4, E, N);
            gated.ResolvedCount.Should().Be(1);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Resolved>();
            gated.Entries[0].Reason.Should().Contain("ledger-verified");

            // Layer 2: Self-Cert chain → motionEnergy fails → signed receipt.
            var perAxis = BuildPerAxis();
            perAxis[0].Axis.Should().Be(SelfCertAxis.VideoMotionEnergy);
            perAxis[0].Verdict.Should().Be(SelfCertAxis.VerdictFail);
            perAxis[0].Reason.Should().Contain(VideoQualityProbe.FrozenGradientRejected);

            var agg = SelfCertAggregator.Aggregate(perAxis, new SelfCertAggregateInputs(
                Seed: "seed-d6real",
                ModelVersionWeightsHash: "weights-d6real",
                PrivacyFrozen: false,
                RegenAttempts: 0,
                MaxRegenAttempts: 2,
                RegenEligibleAxes: SelfCertAggregator.DefaultRegenEligibleAxes));
            agg.FinalVerdict.Should().Be(SelfCertAxis.AggregateRegenAxis);
            agg.RegenAxis.Should().Be(SelfCertAxis.VideoMotionEnergy);

            var mp4Sha = Mp4ContentHash.ComputeSha256Hex(mp4);
            var unsigned = SelfCertReceiptAssembler.Assemble(
                "d6real-job", "selfcert-gate", seed: 42L, perAxis, agg, mp4Sha);
            var signed = SelfCertReceiptSigner.Sign(unsigned, D, E, N);
            SelfCertReceiptSidecar.Write(signed, mp4);

            // Both layers verify true on untouched chain.
            AssetIngestPipeline.Verify(mp4, E, N).Should().BeTrue();
            SelfCertReceiptSidecar.Verify(mp4, E, N).Should().BeTrue();
        }
        finally { Cleanup(mp4); }
    }

    // -- 3. Tamper the mp4 → BOTH layers fail truthfully --
    [Fact]
    public void TamperMp4_BothLayersFail()
    {
        var mp4 = CopyFixtureToTemp();
        try
        {
            AssetIngestPipeline.Ingest(mp4, AssetKind3D.RefPlate, "src://x", "CC0-1.0", D, E, N);
            var perAxis = BuildPerAxis();
            var agg = SelfCertAggregator.Aggregate(perAxis, new SelfCertAggregateInputs(
                Seed: "s", ModelVersionWeightsHash: "w", PrivacyFrozen: false,
                RegenAttempts: 0, MaxRegenAttempts: 2,
                RegenEligibleAxes: SelfCertAggregator.DefaultRegenEligibleAxes));
            var mp4Sha = Mp4ContentHash.ComputeSha256Hex(mp4);
            var signed = SelfCertReceiptSigner.Sign(
                SelfCertReceiptAssembler.Assemble("d6t", "g", 1L, perAxis, agg, mp4Sha),
                D, E, N);
            SelfCertReceiptSidecar.Write(signed, mp4);

            // Tamper byte 0.
            using (var fs = new FileStream(mp4, FileMode.Open, FileAccess.ReadWrite))
            {
                fs.Seek(0, SeekOrigin.Begin);
                int b = fs.ReadByte();
                fs.Seek(0, SeekOrigin.Begin);
                fs.WriteByte((byte)(b ^ 0x01));
            }

            // Asset ledger layer detects.
            AssetIngestPipeline.Verify(mp4, E, N).Should().BeFalse();

            var gated = LedgerVerifiedAssetGate.Apply(SyntheticResolvedTrace(Candidate()), _ => mp4, E, N);
            gated.BlockedCount.Should().Be(1);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Blocked>();
            gated.Entries[0].Reason.Should().Contain("ledger-verify-failed");

            // Self-Cert layer detects (mp4 sha changed).
            SelfCertReceiptSidecar.Verify(mp4, E, N).Should().BeFalse();
        }
        finally { Cleanup(mp4); }
    }

    // -- 4. Tamper the ASSET sidecar JSON → gate demotes; SelfCert sidecar in isolation untouched --
    [Fact]
    public void TamperAssetSidecar_GateDemote_SelfCertSidecarIndependent()
    {
        var mp4 = CopyFixtureToTemp();
        try
        {
            AssetIngestPipeline.Ingest(mp4, AssetKind3D.RefPlate, "src://x", "CC0-1.0", D, E, N);
            var perAxis = BuildPerAxis();
            var agg = SelfCertAggregator.Aggregate(perAxis, new SelfCertAggregateInputs(
                Seed: "s", ModelVersionWeightsHash: "w", PrivacyFrozen: false,
                RegenAttempts: 0, MaxRegenAttempts: 2,
                RegenEligibleAxes: SelfCertAggregator.DefaultRegenEligibleAxes));
            var mp4Sha = Mp4ContentHash.ComputeSha256Hex(mp4);
            var signed = SelfCertReceiptSigner.Sign(
                SelfCertReceiptAssembler.Assemble("d6t2", "g", 1L, perAxis, agg, mp4Sha),
                D, E, N);
            SelfCertReceiptSidecar.Write(signed, mp4);

            // Mutate asset sidecar JSON license tag.
            var assetSidecar = mp4 + AssetIngestPipeline.SidecarSuffix;
            File.WriteAllText(assetSidecar, File.ReadAllText(assetSidecar).Replace("CC0-1.0", "CC0-1.1"));

            // Gate demotes (asset layer broken).
            var gated = LedgerVerifiedAssetGate.Apply(SyntheticResolvedTrace(Candidate()), _ => mp4, E, N);
            gated.BlockedCount.Should().Be(1);

            // Self-Cert sidecar verifies independently (different artefact).
            SelfCertReceiptSidecar.Verify(mp4, E, N).Should().BeTrue();
        }
        finally { Cleanup(mp4); }
    }

    // -- 5. Procedural-fallback honesty: missing on-disk asset → Generated, not false-Resolved --
    [Fact]
    public void ProceduralFallback_GeneratedEntryStaysGenerated_NoSidecar()
    {
        var spec = Spec();
        var cand = Candidate();
        var gen = new ResolutionTraceEntry.Generated(spec, cand, CreatedNewRow: true, Reason: "cinema.assets.real.d6|procedural-required");
        var trace = new ResolutionTrace(
            Entries: ImmutableArray.Create<ResolutionTraceEntry>(gen),
            ResolvedCount: 0,
            GeneratedCount: 1,
            BlockedCount: 0,
            FactoryRefusedCount: 0,
            Reason: "test");
        // resolver returns null → no path on disk → gate passes through.
        var gated = LedgerVerifiedAssetGate.Apply(trace, _ => null, E, N);
        gated.GeneratedCount.Should().Be(1);
        gated.BlockedCount.Should().Be(0);
        gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Generated>();
    }
}
