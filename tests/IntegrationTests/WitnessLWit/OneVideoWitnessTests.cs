// Bharat Cinema OS - Phase L-WIT - OneVideoWitness tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService).
// Trait Phase value can contain "L-WIT" because the charter filter
// only matches FullyQualifiedName.
//
// Tests verify:
//   * Witness(launch, mp4, wav) signs a binding receipt that
//     pins the L6 launch hash + mp4 hash + wav hash + sizes.
//   * Honesty axis (WitnessMode) reflects RUN_REAL_RENDER at
//     witness time.
//   * Rejects unsigned / non-Pass / wrong-cell launch receipts.
//   * Rejects missing / empty mp4 + wav.
//   * RequireRealEngineWitness gates UAT correctly.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Cinematic3D;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Continuity.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.Witness.V1;
using Xunit;

namespace IntegrationTests.WitnessLWit;

[Trait("Phase", "L-WIT-OneVideoWitness")]
public sealed class OneVideoWitnessTests : IDisposable
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_lwit_lead";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";
    private const string FormatTag = "F1-full-3d-runtime-cinema";
    private const string Embodiment = "embodiment_krishna";

    private readonly string _tempDir;

    public OneVideoWitnessTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "bharat-lwit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    // ====================== Launch fixture builders ======================
    // (Mirrors LaunchL6/OneVideoLaunchGateTests pattern.)

    private static byte[][] RealFrames(int count, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            byte v = (byte)(0x10 + i * 0x30);
            for (int j = 0; j < len; j++) arr[i][j] = (byte)((v + j * 7) & 0xFF);
        }
        return arr;
    }

    private static IReadOnlyList<PhonemeOnset> Phonemes() => new[]
    {
        new PhonemeOnset(100, "K"),
        new PhonemeOnset(200, "R"),
        new PhonemeOnset(300, "I"),
    };

    private static IReadOnlyList<MouthShapeSample> MouthShapes() => new[]
    {
        new MouthShapeSample(0, "M"),
        new MouthShapeSample(100, "O"),
        new MouthShapeSample(200, "A"),
        new MouthShapeSample(300, "I"),
    };

    private readonly record struct Chain(
        EnsEmotionalTensor Ens,
        MeiEnvironmentReceipt Mei,
        CmsRigCurveReceipt Cms,
        EspBgmReceipt Esp,
        RviVfxReceipt Rvi,
        UpcPerformancePlanReceipt Plan,
        LipsyncTruthReceipt Lipsync,
        EnvironmentReactivityReceipt Env);

    private static Chain BuildChain(string beat)
    {
        var ens = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat, 0.6, 0.8, 0.2, 0.7, 0.9, 0.1, 0.9, 0.3), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var cms = CmsRigCurveSigner.Sign(
            CmsRigCurveSigner.Assemble(ens, Embodiment), D, E, N);
        var esp = EspBgmSigner.Sign(
            EspBgmSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var rvi = RviVfxSigner.Sign(
            RviVfxSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var plan = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble(
            storyNodeId: "node_lwit",
            nativityLane: NativityTag,
            embodimentId: Embodiment,
            tensor: ens,
            rigCurvesHashBlake2b: cms.CurveHashBlake2b,
            cameraPathHashBlake2b: new string('2', 64),
            environmentHashBlake2b: mei.EnvironmentHashBlake2b,
            bgmStemsHashBlake2b: esp.BgmHashBlake2b,
            vfxCuesHashBlake2b: rvi.VfxHashBlake2b,
            lipsyncCurvesHashBlake2b: new string('6', 64)), D, E, N);
        var frames = RealFrames(5);
        var lipsync = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect(beat, Phonemes(), MouthShapes()), D, E, N);
        var env = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(beat, mei, frames), D, E, N);
        return new Chain(ens, mei, cms, esp, rvi, plan, lipsync, env);
    }

    private static NoIllusionContractReceipt RealDecl() =>
        NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(
                PerformanceContractTag.RealPerformance,
                characterMotionKind: "rig-curve",
                lipsyncKind: "phoneme-shape-key",
                environmentMotionKind: "mei-reactive",
                bgmKind: NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
                vfxKind: NoIllusionContractReceipt.VfxKindRuntimeEmergent),
            D, E, N);

    private static PerformanceContractReceipt BuildContract(string beat)
    {
        var c = BuildChain(beat);
        return PerformanceContractAuditor.Audit(
            beat, RealDecl(), c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi,
            D, E, N, acceptSlideshow: false);
    }

    private static FrameBundleReceipt BuildBundle(string beatId, int frameCount)
    {
        var frames = RealFrames(frameCount);
        var tensor = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, 0.6, 0.7, 0.4, 0.5, 0.6, 0.3, 0.5, 0.4), D, E, N);
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, "krishna"), D, E, N);
        var erm = ErmRenderSigner.Sign(
            ErmRenderSigner.Assemble(tensor, "T7KrishnaArjunaMythology", "N13Sanskrit"), D, E, N);
        var script = RiggedArmatureBpyScript.Sign(
            RiggedArmatureBpyScript.Generate(cms, erm, frameCount), D, E, N);
        return EeveeNextRunner.Sign(
            EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub), D, E, N);
    }

    private static CtveDemoAuthorisationReceipt BuildAuthorisation(string beatId, int frameCount)
    {
        var frames = RealFrames(frameCount);
        var ens = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, 0.6, 0.8, 0.2, 0.7, 0.9, 0.1, 0.9, 0.3), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(ens, "founders-arc", "bharat-classical"), D, E, N);
        var phash = PlaceholderPHashGuard.Sign(PlaceholderPHashGuard.Inspect(beatId, frames), D, E, N);
        var motion = MotionLivenessGuard.Sign(MotionLivenessGuard.Inspect(beatId, frames), D, E, N);
        var lipsync = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect(beatId, Phonemes(), MouthShapes()), D, E, N);
        var env = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(beatId, mei, frames), D, E, N);
        var score = CinematicIntegrityScorer.Sign(
            CinematicIntegrityScorer.Score(beatId, phash, motion, lipsync, env, ens, mei), D, E, N);
        return CtveDemoGate.Authorise(beatId, phash, motion, lipsync, env, score, D, E, N);
    }

    private static ThirtySecondDemoComposer.Beat BuildI4Beat(string beatId, int frameCount) =>
        new(BuildBundle(beatId, frameCount), BuildAuthorisation(beatId, frameCount));

    private static ThirtySecondDemoReceipt BuildDemo() =>
        ThirtySecondDemoComposer.Compose(new[]
        {
            BuildI4Beat(Beat, 240),
            BuildI4Beat("beat_lwit_b", 240),
            BuildI4Beat("beat_lwit_c", 240),
        }, D, E, N, framesPerSecond: 24, requiredSeconds: 30.0);

    private static WavBundleReceipt BuildWav()
    {
        var esp = EspBgmSigner.Sign(
            EspBgmSigner.Assemble(
                EnsEmotionalTensorSigner.Sign(
                    EnsEmotionalTensorSigner.Assemble(Beat, 0.6, 0.8, 0.2, 0.7, 0.9, 0.1, 0.9, 0.3), D, E, N),
                StoryTag, NativityTag),
            D, E, N);
        var lib = MotifLibrarySigner.Sign(MotifLibrarySigner.Assemble(
            libraryId: "lib-lwit",
            entries: new[] { new MotifEntry(StoryTag, NativityTag, 220.0, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);
        return EspBgmSynthesiser.Sign(EspBgmSynthesiser.Bundle(esp, lib, 1.0), D, E, N);
    }

    private static CharacterIdentity Krishna() =>
        CharacterIdentityRegistry.Resolve("narrator", "traditional");

    private static IdentityContinuityWitnessReceipt BuildIdentityWitness()
    {
        var a = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_lwit_id_a", StoryTag, NativityTag, Krishna()), D, E, N);
        var b = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_lwit_id_b", StoryTag, NativityTag, Krishna()), D, E, N);
        return IdentityContinuityWitness.Witness(a, b, D, E, N);
    }

    private static PleN1TeluguGrammarAuditReceipt BuildPleN1Audit()
    {
        var packet = PleGrammarSigner.Sign(PleN1TeluguGrammarLock.BuildLocked(), D, E, N);
        return PleN1TeluguGrammarLock.Audit(packet, D, E, N);
    }

    private static OneVideoLaunchReceipt BuildHealthyLaunch() =>
        OneVideoLaunchGate.Authorise(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            BuildAuthorisation(Beat, 240),
            BuildDemo(),
            BuildContract(Beat),
            BuildWav(),
            BuildIdentityWitness(),
            BuildPleN1Audit(),
            D, E, N);

    // ====================== Artefact helpers ======================

    private string Mp4(string name = "story.mp4", int seed = 0x33)
    {
        var path = Path.Combine(_tempDir, name);
        var bytes = new byte[256];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)((seed + i * 11) & 0xFF);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string Wav(string name = "score.wav", int seed = 0x77)
    {
        var path = Path.Combine(_tempDir, name);
        var bytes = new byte[512];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)((seed + i * 13) & 0xFF);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string EmptyFile(string name)
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllBytes(path, Array.Empty<byte>());
        return path;
    }

    // ====================== Tests ======================

    [Fact]
    public void Witness_happy_path_signs_and_verifies()
    {
        var launch = BuildHealthyLaunch();
        var r = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);

        r.Schema.Should().Be(OneVideoWitnessReceipt.SchemaTag);
        r.StoryAxisTag.Should().Be(StoryTag);
        r.NativityAxisTag.Should().Be(NativityTag);
        r.FormatAxisTag.Should().Be(FormatTag);
        r.LaunchHashBlake2b.Should().Be(launch.LaunchHashBlake2b);
        r.WitnessHashBlake2b.Should().NotBeEmpty();
        r.BindingHashBlake2b.Should().NotBeEmpty();
        OneVideoWitness.Verify(r, E, N).Should().BeTrue();
    }

    [Fact]
    public void Witness_records_mp4_and_wav_hashes_and_sizes()
    {
        var launch = BuildHealthyLaunch();
        var mp4 = Mp4();
        var wav = Wav();
        var r = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, mp4, wav, D, E, N);

        r.Mp4Path.Should().Be(mp4);
        r.WavPath.Should().Be(wav);
        r.Mp4SizeBytes.Should().Be(new FileInfo(mp4).Length);
        r.WavSizeBytes.Should().Be(new FileInfo(wav).Length);
        r.Mp4SizeBytes.Should().BeGreaterThan(0);
        r.WavSizeBytes.Should().BeGreaterThan(0);
        r.Mp4HashBlake2b.Should().NotBeEmpty();
        r.WavHashBlake2b.Should().NotBeEmpty();
        r.Mp4HashBlake2b.Should().NotBe(r.WavHashBlake2b);
    }

    [Fact]
    public void Witness_replay_is_byte_identical()
    {
        var launch = BuildHealthyLaunch();
        var mp4 = Mp4();
        var wav = Wav();
        var a = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, mp4, wav, D, E, N);
        var b = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, mp4, wav, D, E, N);
        a.WitnessHashBlake2b.Should().Be(b.WitnessHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.BindingHashBlake2b.Should().Be(b.BindingHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verification_of_witness_receipt()
    {
        var launch = BuildHealthyLaunch();
        var r = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);
        var bad = r with { Mp4SizeBytes = r.Mp4SizeBytes + 1 };
        OneVideoWitness.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Charter_witness_mode_is_charter_stub_under_charter()
    {
        // Charter never sets RUN_REAL_RENDER=1; if some other test
        // leaked the env var, skip this assertion.
        if (OneVideoWitness.IsRealEngineMode()) return;
        var launch = BuildHealthyLaunch();
        var r = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);
        r.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeCharterStub);
    }

    [Fact]
    public void Rejects_launch_with_invalid_signature()
    {
        var launch = BuildHealthyLaunch();
        var forged = launch with { SignatureHex = "DEADBEEF" };
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            forged, Mp4(), Wav(), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageLaunchSignature);
    }

    [Fact]
    public void Rejects_launch_with_pass_false()
    {
        var launch = BuildHealthyLaunch();
        // Re-sign with Pass=false so the signature stage passes
        // and we land at the pass stage.
        var resigned = OneVideoLaunchGate.Sign(launch with { Pass = false }, D, E, N);
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            resigned, Mp4(), Wav(), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageLaunchPass);
    }

    [Fact]
    public void Rejects_launch_with_wrong_story_axis()
    {
        var launch = BuildHealthyLaunch();
        var resigned = OneVideoLaunchGate.Sign(launch with { StoryAxisTag = "T1-news" }, D, E, N);
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            resigned, Mp4(), Wav(), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageStoryAxis);
    }

    [Fact]
    public void Rejects_launch_with_wrong_nativity_axis()
    {
        var launch = BuildHealthyLaunch();
        var resigned = OneVideoLaunchGate.Sign(launch with { NativityAxisTag = "N2-tamil" }, D, E, N);
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            resigned, Mp4(), Wav(), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageNativityAxis);
    }

    [Fact]
    public void Rejects_launch_with_wrong_format_axis()
    {
        var launch = BuildHealthyLaunch();
        var resigned = OneVideoLaunchGate.Sign(launch with { FormatAxisTag = "F0-slideshow" }, D, E, N);
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            resigned, Mp4(), Wav(), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageFormatAxis);
    }

    [Fact]
    public void Rejects_missing_mp4_file()
    {
        var launch = BuildHealthyLaunch();
        var missing = Path.Combine(_tempDir, "no-such.mp4");
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, missing, Wav(), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageMp4);
    }

    [Fact]
    public void Rejects_missing_wav_file()
    {
        var launch = BuildHealthyLaunch();
        var missing = Path.Combine(_tempDir, "no-such.wav");
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), missing, D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageWav);
    }

    [Fact]
    public void Rejects_empty_mp4_file()
    {
        var launch = BuildHealthyLaunch();
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, EmptyFile("empty.mp4"), Wav(), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageMp4);
    }

    [Fact]
    public void Rejects_empty_wav_file()
    {
        var launch = BuildHealthyLaunch();
        FluentActions.Invoking(() => OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), EmptyFile("empty.wav"), D, E, N))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageWav);
    }

    [Fact]
    public void RequireRealEngineWitness_throws_on_charter_stub()
    {
        if (OneVideoWitness.IsRealEngineMode()) return; // skip under live mode
        var launch = BuildHealthyLaunch();
        var r = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);
        r.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeCharterStub);
        FluentActions.Invoking(() => OneVideoWitness.RequireRealEngineWitness(r))
            .Should().Throw<OneVideoWitnessFailedException>()
            .Where(ex => ex.Stage == OneVideoWitnessReceipt.StageMode);
    }

    [Fact]
    public void RequireRealEngineWitness_accepts_real_engine_mode_receipt()
    {
        var launch = BuildHealthyLaunch();
        var r = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);
        // Re-sign the receipt as if it had been produced under
        // RUN_REAL_RENDER=1, then the production gate must accept.
        var resigned = OneVideoWitness.Sign(
            r with { WitnessMode = OneVideoWitnessReceipt.WitnessModeRealEngine }, D, E, N);
        OneVideoWitness.RequireRealEngineWitness(resigned);
        OneVideoWitness.Verify(resigned, E, N).Should().BeTrue();
    }

    [Fact]
    public void Locked_witness_axis_constants_pin_N1_F1()
    {
        OneVideoWitnessReceipt.WitnessNativityAxisTag.Should().Be("N1-telugu");
        OneVideoWitnessReceipt.WitnessFormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
    }

    [Fact]
    public void Witness_end_to_end_pin_under_T7_N1_F1()
    {
        var launch = BuildHealthyLaunch();
        var r = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);
        r.StoryAxisTag.Should().Be("T7-krishna-arjuna");
        r.NativityAxisTag.Should().Be("N1-telugu");
        r.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        r.LaunchHashBlake2b.Should().Be(launch.LaunchHashBlake2b);
        r.Mp4SizeBytes.Should().BeGreaterThan(0);
        r.WavSizeBytes.Should().BeGreaterThan(0);
        OneVideoWitness.Verify(r, E, N).Should().BeTrue();
    }
}
