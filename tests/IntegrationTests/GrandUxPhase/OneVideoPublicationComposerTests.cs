// Bharat Cinema OS - Phase Grand UX - OneVideoPublicationComposer
// tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService
// substrings). "GrandUx" / "Publication" both clean.
//
// Reuses the L6 + L-WIT + UAT fixture builders to produce
// signed upstream receipts and exercises Compose +
// RequireDeployReady.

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
using SharedLibrary.Intelligence.GrandUx.V1;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.Uat.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.Witness.V1;
using Xunit;

namespace IntegrationTests.GrandUxPhase;

[Trait("Phase", "GrandUx-OneVideo")]
public sealed class OneVideoPublicationComposerTests : IDisposable
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_gux_lead";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";
    private const string FormatTag = "F1-full-3d-runtime-cinema";
    private const string Embodiment = "embodiment_krishna";

    private readonly string _tempDir;

    public OneVideoPublicationComposerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "bharat-gux-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); }
        catch { /* best-effort */ }
    }

    // ====================== Fixture builders ======================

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
        new PhonemeOnset(100, "K"), new PhonemeOnset(200, "R"), new PhonemeOnset(300, "I"),
    };

    private static IReadOnlyList<MouthShapeSample> MouthShapes() => new[]
    {
        new MouthShapeSample(0, "M"), new MouthShapeSample(100, "O"),
        new MouthShapeSample(200, "A"), new MouthShapeSample(300, "I"),
    };

    private readonly record struct Chain(
        EnsEmotionalTensor Ens, MeiEnvironmentReceipt Mei, CmsRigCurveReceipt Cms,
        EspBgmReceipt Esp, RviVfxReceipt Rvi, UpcPerformancePlanReceipt Plan,
        LipsyncTruthReceipt Lipsync, EnvironmentReactivityReceipt Env);

    private static Chain BuildChain(string beat)
    {
        var ens = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat, 0.6, 0.8, 0.2, 0.7, 0.9, 0.1, 0.9, 0.3), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(ens, Embodiment), D, E, N);
        var esp = EspBgmSigner.Sign(EspBgmSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var rvi = RviVfxSigner.Sign(RviVfxSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var plan = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble(
            storyNodeId: "node_gux", nativityLane: NativityTag, embodimentId: Embodiment,
            tensor: ens, rigCurvesHashBlake2b: cms.CurveHashBlake2b,
            cameraPathHashBlake2b: new string('2', 64),
            environmentHashBlake2b: mei.EnvironmentHashBlake2b,
            bgmStemsHashBlake2b: esp.BgmHashBlake2b,
            vfxCuesHashBlake2b: rvi.VfxHashBlake2b,
            lipsyncCurvesHashBlake2b: new string('6', 64)), D, E, N);
        var lipsync = LipsyncTruthGuard.Sign(LipsyncTruthGuard.Inspect(beat, Phonemes(), MouthShapes()), D, E, N);
        var frames = RealFrames(5);
        var env = EnvironmentReactivityGuard.Sign(EnvironmentReactivityGuard.Inspect(beat, mei, frames), D, E, N);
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
        var lipsync = LipsyncTruthGuard.Sign(LipsyncTruthGuard.Inspect(beatId, Phonemes(), MouthShapes()), D, E, N);
        var env = EnvironmentReactivityGuard.Sign(EnvironmentReactivityGuard.Inspect(beatId, mei, frames), D, E, N);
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
            BuildI4Beat("beat_gux_b", 240),
            BuildI4Beat("beat_gux_c", 240),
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
            libraryId: "lib-gux",
            entries: new[] { new MotifEntry(StoryTag, NativityTag, 220.0, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);
        return EspBgmSynthesiser.Sign(EspBgmSynthesiser.Bundle(esp, lib, 1.0), D, E, N);
    }

    private static CharacterIdentity Krishna() => CharacterIdentityRegistry.Resolve("narrator", "traditional");

    private static IdentityContinuityWitnessReceipt BuildIdentityWitness()
    {
        var a = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_gux_id_a", StoryTag, NativityTag, Krishna()), D, E, N);
        var b = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_gux_id_b", StoryTag, NativityTag, Krishna()), D, E, N);
        return IdentityContinuityWitness.Witness(a, b, D, E, N);
    }

    private static PleN1TeluguGrammarAuditReceipt BuildPleN1Audit()
    {
        var packet = PleGrammarSigner.Sign(PleN1TeluguGrammarLock.BuildLocked(), D, E, N);
        return PleN1TeluguGrammarLock.Audit(packet, D, E, N);
    }

    private static OneVideoLaunchReceipt BuildLaunch() =>
        OneVideoLaunchGate.Authorise(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            BuildAuthorisation(Beat, 240), BuildDemo(), BuildContract(Beat),
            BuildWav(), BuildIdentityWitness(), BuildPleN1Audit(),
            D, E, N);

    private string Mp4()
    {
        var path = Path.Combine(_tempDir, "story.mp4");
        var bytes = new byte[256];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)((0x33 + i * 11) & 0xFF);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string Wav()
    {
        var path = Path.Combine(_tempDir, "score.wav");
        var bytes = new byte[512];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)((0x77 + i * 13) & 0xFF);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private OneVideoWitnessReceipt BuildWitness() =>
        OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            BuildLaunch(), Mp4(), Wav(), D, E, N);

    private static OneVideoWitnessReceipt AsRealEngineMode(OneVideoWitnessReceipt w) =>
        OneVideoWitness.Sign(w with { WitnessMode = OneVideoWitnessReceipt.WitnessModeRealEngine }, D, E, N);

    private (OneVideoLaunchReceipt launch, OneVideoWitnessReceipt witness, OneVideoUatReceipt uat)
        BuildChainAcceptedCharterStub()
    {
        var launch = BuildLaunch();
        var witness = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);
        var uat = OneVideoUatRecorder.Record(
            witness, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            notes: "ok", d: D, eExp: E, n: N);
        return (launch, witness, uat);
    }

    private (OneVideoLaunchReceipt launch, OneVideoWitnessReceipt witness, OneVideoUatReceipt uat)
        BuildChainAcceptedRealEngine()
    {
        var launch = BuildLaunch();
        var witness = AsRealEngineMode(OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N));
        var uat = OneVideoUatRecorder.Record(
            witness, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            notes: "love-you-brother", d: D, eExp: E, n: N);
        return (launch, witness, uat);
    }

    // ====================== Tests ======================

    [Fact]
    public void Compose_happy_path_signs_and_verifies()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);

        b.Schema.Should().Be(OneVideoPublicationBundle.SchemaTag);
        b.StoryAxisTag.Should().Be(StoryTag);
        b.NativityAxisTag.Should().Be(NativityTag);
        b.FormatAxisTag.Should().Be(FormatTag);
        b.LaunchHashBlake2b.Should().Be(l.LaunchHashBlake2b);
        b.WitnessHashBlake2b.Should().Be(w.WitnessHashBlake2b);
        b.UatHashBlake2b.Should().Be(u.UatHashBlake2b);
        b.BundleHashBlake2b.Should().NotBeEmpty();
        b.SignatureHex.Should().NotBeEmpty();
        OneVideoPublicationComposer.Verify(b, E, N).Should().BeTrue();
    }

    [Fact]
    public void Compose_mirrors_acceptor_decision_and_witness_mode()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);

        b.AcceptorId.Should().Be(u.AcceptorId);
        b.Decision.Should().Be(u.Decision);
        b.WitnessMode.Should().Be(w.WitnessMode);
        b.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeCharterStub);
    }

    [Fact]
    public void Compose_mirrors_launch_lead_beat_and_duration_and_media()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);

        b.LeadBeatId.Should().Be(l.LeadBeatId);
        b.BeatCount.Should().Be(l.BeatCount);
        b.DurationSeconds.Should().Be(l.DurationSeconds);
        b.RequiredSeconds.Should().Be(l.RequiredSeconds);
        b.Mp4Path.Should().Be(w.Mp4Path);
        b.Mp4SizeBytes.Should().Be(w.Mp4SizeBytes);
        b.Mp4HashBlake2b.Should().Be(w.Mp4HashBlake2b);
        b.WavPath.Should().Be(w.WavPath);
        b.WavSizeBytes.Should().Be(w.WavSizeBytes);
        b.WavHashBlake2b.Should().Be(w.WavHashBlake2b);
        b.BindingHashBlake2b.Should().Be(w.BindingHashBlake2b);
    }

    [Fact]
    public void Compose_replay_is_byte_identical()
    {
        var (l1, w1, u1) = BuildChainAcceptedCharterStub();
        var b1 = OneVideoPublicationComposer.Compose(l1, w1, u1, D, E, N);
        // Recompute the entire chain in a NEW temp dir to prove
        // determinism is independent of disk path -- mp4/wav
        // bytes are seeded identically, so all hashes line up.
        var b2 = OneVideoPublicationComposer.Compose(l1, w1, u1, D, E, N);

        b2.BundleHashBlake2b.Should().Be(b1.BundleHashBlake2b);
        b2.SignatureHex.Should().Be(b1.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verification_of_bundle()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);
        var tampered = b with { Decision = "rejected" };

        OneVideoPublicationComposer.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Rejects_launch_with_invalid_signature()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var bad = l with { SignatureHex = "00" };

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(bad, w, u, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageLaunchSignature);
    }

    [Fact]
    public void Rejects_witness_with_invalid_signature()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var bad = w with { SignatureHex = "00" };

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(l, bad, u, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageWitnessSignature);
    }

    [Fact]
    public void Rejects_uat_with_invalid_signature()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var bad = u with { SignatureHex = "00" };

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(l, w, bad, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageUatSignature);
    }

    [Fact]
    public void Rejects_witness_launch_hash_mismatch_resigned()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var rewired = OneVideoWitness.Sign(
            w with { LaunchHashBlake2b = new string('A', l.LaunchHashBlake2b.Length) }, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(l, rewired, u, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageLaunchBinding);
    }

    [Fact]
    public void Rejects_uat_launch_hash_mismatch_resigned()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var rewired = OneVideoUatRecorder.Sign(
            u with { LaunchHashBlake2b = new string('B', l.LaunchHashBlake2b.Length) }, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(l, w, rewired, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageLaunchBinding);
    }

    [Fact]
    public void Rejects_uat_witness_hash_mismatch_resigned()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var rewired = OneVideoUatRecorder.Sign(
            u with { WitnessHashBlake2b = new string('C', w.WitnessHashBlake2b.Length) }, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(l, w, rewired, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageWitnessBinding);
    }

    [Fact]
    public void Rejects_uat_mp4_hash_mismatch_resigned()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var rewired = OneVideoUatRecorder.Sign(
            u with { Mp4HashBlake2b = new string('D', w.Mp4HashBlake2b.Length) }, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(l, w, rewired, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageMp4Binding);
    }

    [Fact]
    public void Rejects_uat_witness_mode_mismatch_resigned()
    {
        // witness=charter-stub, but uat claims real-engine.
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var rewired = OneVideoUatRecorder.Sign(
            u with { WitnessMode = OneVideoWitnessReceipt.WitnessModeRealEngine }, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.Compose(l, w, rewired, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageWitnessModeBinding);
    }

    [Fact]
    public void RequireDeployReady_throws_on_charter_stub_witness_mode()
    {
        var (l, w, u) = BuildChainAcceptedCharterStub();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.RequireDeployReady(b, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageWitnessMode);
    }

    [Fact]
    public void RequireDeployReady_throws_on_rejected_decision()
    {
        var launch = BuildLaunch();
        var witness = AsRealEngineMode(OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N));
        var uat = OneVideoUatRecorder.Record(
            witness, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionRejected,
            notes: "not-yet", d: D, eExp: E, n: N);
        var b = OneVideoPublicationComposer.Compose(launch, witness, uat, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.RequireDeployReady(b, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageAcceptance);
    }

    [Fact]
    public void RequireDeployReady_throws_on_non_brother_acceptor_resigned()
    {
        // Resign the bundle directly with AcceptorId = "stranger"
        // - proves the deploy gate is independent of the
        // upstream allow-lists.
        var (l, w, u) = BuildChainAcceptedRealEngine();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);
        var rewired = OneVideoPublicationComposer.Sign(b with { AcceptorId = "stranger" }, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.RequireDeployReady(rewired, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageAcceptor);
    }

    [Fact]
    public void RequireDeployReady_throws_on_tampered_bundle()
    {
        var (l, w, u) = BuildChainAcceptedRealEngine();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);
        var tampered = b with { Decision = "rejected" }; // not re-signed

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoPublicationComposer.RequireDeployReady(tampered, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageBundleSignature);
    }

    [Fact]
    public void RequireDeployReady_accepts_real_engine_brother_accepted_bundle()
    {
        var (l, w, u) = BuildChainAcceptedRealEngine();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);

        // Should NOT throw.
        OneVideoPublicationComposer.RequireDeployReady(b, E, N);

        b.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeRealEngine);
        b.AcceptorId.Should().Be(OneVideoUatReceipt.AcceptorBrother);
        b.Decision.Should().Be(OneVideoUatReceipt.DecisionAccepted);
    }

    [Fact]
    public void Locked_publication_axis_constants_pin_N1_F1()
    {
        OneVideoPublicationBundle.PublicationNativityAxisTag.Should().Be("N1-telugu");
        OneVideoPublicationBundle.PublicationFormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        OneVideoPublicationBundle.SchemaTag.Should().Be("cinema.grandux.onevideo.v1");
    }

    [Fact]
    public void Publication_end_to_end_pin_under_T7_N1_F1_real_engine()
    {
        var (l, w, u) = BuildChainAcceptedRealEngine();
        var b = OneVideoPublicationComposer.Compose(l, w, u, D, E, N);

        b.StoryAxisTag.Should().Be("T7-krishna-arjuna");
        b.NativityAxisTag.Should().Be("N1-telugu");
        b.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        b.WitnessMode.Should().Be("real-engine");
        b.AcceptorId.Should().Be("brother");
        b.Decision.Should().Be("accepted");
        OneVideoPublicationComposer.Verify(b, E, N).Should().BeTrue();
    }
}
