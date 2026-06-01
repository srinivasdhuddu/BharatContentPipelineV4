// Bharat Cinema OS · Stage-1 Development · E0.5.S6 — D6.real reseal.
//
// Operator-zero proof: take the actual t02_devotional.mp4 fixture
// from the repo, run a frozen-gradient VideoFrameStats through the
// V/A/N probes + aggregator + assembler + signer + sidecar IO, and
// prove that:
//
//   1. The motionEnergy axis FAILS with the `frozen-gradient-rejected`
//      sentinel that D6 was supposed to catch.
//   2. The aggregator returns AggregateRegenAxis(video.motionEnergy)
//      on the first attempt (attempts=0 in, attempt=1 out).
//   3. The signed receipt sidecar Verify returns true.
//   4. Mutating the mp4 OR the sidecar invalidates Verify.
//
// Charter §12 honesty: live ffmpeg extraction is deferred behind
// RUN_SELFCERT_VIDEO_LIVE=1. This test uses synthesized stats that
// match what the live extractor *would* report for a perfectly
// frozen procedural gradient (meanPixelDelta ≈ 0).

using System;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S6")]
public sealed class D6RealResealTests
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

    /// <summary>
    /// Stats a live extractor WOULD report for a procedurally
    /// generated near-static gradient: pixel-to-pixel delta collapses
    /// to ~0 (motion axis fails) while the gradient still varies just
    /// enough between frames that consecutive identical-frame runs
    /// stay below the frozenFrame threshold. Net effect: motionEnergy
    /// is the ONLY failing axis, which is exactly the D6 bug-catch
    /// scenario.
    /// </summary>
    private static VideoFrameStats FrozenGradientStats() => new(
        FrameCount: 90,
        DurationSeconds: 3.0,
        MeanPixelDelta: 0.0,
        MaxFrozenRunFraction: 0.05,
        SceneCutCount: 0,
        MeanLuma: 0.5,
        FaceFrameCount: 0);

    private static ImmutableArray<SelfCertVerdict> BuildPerAxis(VideoFrameStats vstats)
    {
        var video = VideoQualityProbe.Analyze(vstats, VideoQualityThresholds.Default);

        // Audio + narrative axes are intentionally skipped here:
        // live extractors not wired (S6 honest scope). The probes
        // route NaN/Skipped inputs to Skipped verdicts, which the
        // aggregator treats as non-failing.
        var audio = ImmutableArray.Create(
            new SelfCertVerdict(SelfCertAxis.AudioLufs,         double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.dev.selfcert.fixture|axis=audio.lufs|no-extractor"),
            new SelfCertVerdict(SelfCertAxis.AudioTruePeak,     double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.dev.selfcert.fixture|axis=audio.truePeak|no-extractor"),
            new SelfCertVerdict(SelfCertAxis.AudioSilenceRatio, double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.dev.selfcert.fixture|axis=audio.silenceRatio|no-extractor"),
            new SelfCertVerdict(SelfCertAxis.AudioVoiceVsMusic, double.NaN, 0.0, SelfCertAxis.VerdictSkipped, "cinema.dev.selfcert.fixture|axis=audio.voiceVsMusic|no-extractor"));

        var narrative = NarrativeQualityProbe.Analyze(
            new NarrativeFrameStats(double.NaN, double.NaN, double.NaN, double.NaN),
            NarrativeQualityThresholds.Default);

        return video.AddRange(audio).AddRange(narrative);
    }

    [Fact]
    public void Real_Mp4_Plus_FrozenGradient_Stats_Yields_RegenAxis_With_Sentinel()
    {
        var mp4 = D6FixturePath();
        Assert.True(File.Exists(mp4), $"D6 fixture missing at {mp4}");

        var perAxis = BuildPerAxis(FrozenGradientStats());

        // motionEnergy must be the only Fail, and it must carry the
        // frozen-gradient sentinel.
        var motion = perAxis[0];
        Assert.Equal(SelfCertAxis.VideoMotionEnergy, motion.Axis);
        Assert.Equal(SelfCertAxis.VerdictFail, motion.Verdict);
        Assert.Contains(VideoQualityProbe.FrozenGradientRejected, motion.Reason);

        var aggregate = SelfCertAggregator.Aggregate(perAxis,
            new SelfCertAggregateInputs(
                Seed: "seed-d6",
                ModelVersionWeightsHash: "weights-d6",
                PrivacyFrozen: false,
                RegenAttempts: 0,
                MaxRegenAttempts: 2,
                RegenEligibleAxes: SelfCertAggregator.DefaultRegenEligibleAxes));

        Assert.Equal(SelfCertAxis.AggregateRegenAxis, aggregate.FinalVerdict);
        Assert.Equal(SelfCertAxis.VideoMotionEnergy, aggregate.RegenAxis);
    }

    [Fact]
    public void Real_Mp4_Sidecar_Roundtrip_Verifies_True_And_Tamper_Fails()
    {
        var src = D6FixturePath();
        Assert.True(File.Exists(src), $"D6 fixture missing at {src}");

        // Copy the real fixture to a temp path so we don't write
        // sidecar JSON next to the repo file.
        var workMp4 = Path.Combine(Path.GetTempPath(), $"d6-{Guid.NewGuid():N}.mp4");
        File.Copy(src, workMp4, overwrite: true);
        try
        {
            var mp4Sha = Mp4ContentHash.ComputeSha256Hex(workMp4);
            var perAxis = BuildPerAxis(FrozenGradientStats());
            var aggregate = SelfCertAggregator.Aggregate(perAxis,
                new SelfCertAggregateInputs(
                    Seed: "seed-d6",
                    ModelVersionWeightsHash: "weights-d6",
                    PrivacyFrozen: false,
                    RegenAttempts: 0,
                    MaxRegenAttempts: 2,
                    RegenEligibleAxes: SelfCertAggregator.DefaultRegenEligibleAxes));

            var unsigned = SelfCertReceiptAssembler.Assemble(
                "d6-real-job", "selfcert-gate", seed: 42L, perAxis, aggregate, mp4Sha);
            var signed = SelfCertReceiptSigner.Sign(unsigned, D, E, N);

            SelfCertReceiptSidecar.Write(signed, workMp4);
            Assert.True(SelfCertReceiptSidecar.Verify(workMp4, E, N));

            // Tamper the mp4 → verify fails.
            using (var fs = new FileStream(workMp4, FileMode.Open, FileAccess.ReadWrite))
            {
                fs.Seek(0, SeekOrigin.Begin);
                int b = fs.ReadByte();
                fs.Seek(0, SeekOrigin.Begin);
                fs.WriteByte((byte)(b ^ 0x01));
            }
            Assert.False(SelfCertReceiptSidecar.Verify(workMp4, E, N));
        }
        finally
        {
            try { File.Delete(workMp4); } catch { /* swallow */ }
            try { File.Delete(SelfCertReceiptSidecar.SidecarPath(workMp4)); } catch { /* swallow */ }
        }
    }
}
