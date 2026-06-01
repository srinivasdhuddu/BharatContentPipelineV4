// Bharat Cinema OS - Phase UAT - OneVideoUatRecorder tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService).
// "UAT" is fine.
//
// Reuses the L6 + L-WIT fixture builders to produce a signed
// OneVideoWitnessReceipt and runs UAT acceptance over it.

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
using SharedLibrary.Intelligence.Uat.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.Witness.V1;
using Xunit;

namespace IntegrationTests.UatPhase;

[Trait("Phase", "UAT-OneVideo")]
public sealed class OneVideoUatRecorderTests : IDisposable
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_uat_lead";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";
    private const string FormatTag = "F1-full-3d-runtime-cinema";
    private const string Embodiment = "embodiment_krishna";

    private readonly string _tempDir;

    public OneVideoUatRecorderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "bharat-uat-" + Guid.NewGuid().ToString("N"));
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
            storyNodeId: "node_uat", nativityLane: NativityTag, embodimentId: Embodiment,
            tensor: ens, rigCurvesHashBlake2b: cms.CurveHashBlake2b,
            cameraPathHashBlake2b: new string('2', 64),
            environmentHashBlake2b: mei.EnvironmentHashBlake2b,
            bgmStemsHashBlake2b: esp.BgmHashBlake2b,
            vfxCuesHashBlake2b: rvi.VfxHashBlake2b,
            lipsyncCurvesHashBlake2b: new string('6', 64)), D, E, N);
        var frames = RealFrames(5);
        var lipsync = LipsyncTruthGuard.Sign(LipsyncTruthGuard.Inspect(beat, Phonemes(), MouthShapes()), D, E, N);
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
            BuildI4Beat("beat_uat_b", 240),
            BuildI4Beat("beat_uat_c", 240),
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
            libraryId: "lib-uat",
            entries: new[] { new MotifEntry(StoryTag, NativityTag, 220.0, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);
        return EspBgmSynthesiser.Sign(EspBgmSynthesiser.Bundle(esp, lib, 1.0), D, E, N);
    }

    private static CharacterIdentity Krishna() => CharacterIdentityRegistry.Resolve("narrator", "traditional");

    private static IdentityContinuityWitnessReceipt BuildIdentityWitness()
    {
        var a = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_uat_id_a", StoryTag, NativityTag, Krishna()), D, E, N);
        var b = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_uat_id_b", StoryTag, NativityTag, Krishna()), D, E, N);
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

    // ====================== Tests ======================

    [Fact]
    public void Record_happy_path_accepted_signs_and_verifies()
    {
        var w = BuildWitness();
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            notes: "love-you-brother", d: D, eExp: E, n: N);

        uat.Schema.Should().Be(OneVideoUatReceipt.SchemaTag);
        uat.StoryAxisTag.Should().Be(StoryTag);
        uat.NativityAxisTag.Should().Be(NativityTag);
        uat.FormatAxisTag.Should().Be(FormatTag);
        uat.AcceptorId.Should().Be(OneVideoUatReceipt.AcceptorBrother);
        uat.Decision.Should().Be(OneVideoUatReceipt.DecisionAccepted);
        uat.Notes.Should().Be("love-you-brother");
        uat.WitnessHashBlake2b.Should().Be(w.WitnessHashBlake2b);
        uat.LaunchHashBlake2b.Should().Be(w.LaunchHashBlake2b);
        uat.Mp4HashBlake2b.Should().Be(w.Mp4HashBlake2b);
        uat.WavHashBlake2b.Should().Be(w.WavHashBlake2b);
        uat.BindingHashBlake2b.Should().Be(w.BindingHashBlake2b);
        uat.UatHashBlake2b.Should().NotBeEmpty();
        OneVideoUatRecorder.Verify(uat, E, N).Should().BeTrue();
    }

    [Fact]
    public void Record_rejected_decision_still_signs()
    {
        var w = BuildWitness();
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionRejected,
            notes: "needs-another-pass", d: D, eExp: E, n: N);
        uat.Decision.Should().Be(OneVideoUatReceipt.DecisionRejected);
        OneVideoUatRecorder.Verify(uat, E, N).Should().BeTrue();
    }

    [Fact]
    public void Record_mirrors_witness_mode_honesty_axis()
    {
        if (OneVideoWitness.IsRealEngineMode()) return;
        var w = BuildWitness();
        w.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeCharterStub);
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            notes: "", d: D, eExp: E, n: N);
        uat.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeCharterStub);
    }

    [Fact]
    public void Record_replay_is_byte_identical()
    {
        var w = BuildWitness();
        var a = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N);
        var b = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N);
        a.UatHashBlake2b.Should().Be(b.UatHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verification_of_uat_receipt()
    {
        var w = BuildWitness();
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N);
        var bad = uat with { Decision = OneVideoUatReceipt.DecisionRejected };
        OneVideoUatRecorder.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Rejects_witness_with_invalid_signature()
    {
        var w = BuildWitness();
        var forged = w with { SignatureHex = "DEADBEEF" };
        FluentActions.Invoking(() => OneVideoUatRecorder.Record(
                forged, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageWitnessSignature);
    }

    [Fact]
    public void Rejects_witness_with_wrong_story_axis()
    {
        var w = BuildWitness();
        var resigned = OneVideoWitness.Sign(w with { StoryAxisTag = "T1-news" }, D, E, N);
        FluentActions.Invoking(() => OneVideoUatRecorder.Record(
                resigned, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageStoryAxis);
    }

    [Fact]
    public void Rejects_witness_with_wrong_nativity_axis()
    {
        var w = BuildWitness();
        var resigned = OneVideoWitness.Sign(w with { NativityAxisTag = "N2-tamil" }, D, E, N);
        FluentActions.Invoking(() => OneVideoUatRecorder.Record(
                resigned, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageNativityAxis);
    }

    [Fact]
    public void Rejects_witness_with_wrong_format_axis()
    {
        var w = BuildWitness();
        var resigned = OneVideoWitness.Sign(w with { FormatAxisTag = "F0-slideshow" }, D, E, N);
        FluentActions.Invoking(() => OneVideoUatRecorder.Record(
                resigned, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageFormatAxis);
    }

    [Fact]
    public void Rejects_acceptor_not_in_allow_list()
    {
        var w = BuildWitness();
        FluentActions.Invoking(() => OneVideoUatRecorder.Record(
                w, "stranger", OneVideoUatReceipt.DecisionAccepted, "", D, E, N))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageAcceptor);
    }

    [Fact]
    public void Rejects_decision_not_in_allow_list()
    {
        var w = BuildWitness();
        FluentActions.Invoking(() => OneVideoUatRecorder.Record(
                w, OneVideoUatReceipt.AcceptorBrother, "maybe", "", D, E, N))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageDecision);
    }

    [Fact]
    public void RequireProductionAcceptance_throws_on_charter_stub_witness_mode()
    {
        if (OneVideoWitness.IsRealEngineMode()) return;
        var w = BuildWitness();
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N);
        FluentActions.Invoking(() => OneVideoUatRecorder.RequireProductionAcceptance(uat))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageWitnessMode);
    }

    [Fact]
    public void RequireProductionAcceptance_throws_on_rejected_decision()
    {
        var w = AsRealEngineMode(BuildWitness());
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionRejected, "", D, E, N);
        FluentActions.Invoking(() => OneVideoUatRecorder.RequireProductionAcceptance(uat))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageAcceptance);
    }

    [Fact]
    public void RequireProductionAcceptance_throws_on_non_brother_acceptor()
    {
        var w = AsRealEngineMode(BuildWitness());
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted, "", D, E, N);
        // Re-sign with a non-brother acceptor (bypassing the allow-list)
        // to confirm the production gate independently checks acceptor.
        var resigned = OneVideoUatRecorder.Sign(uat with { AcceptorId = "stranger" }, D, E, N);
        FluentActions.Invoking(() => OneVideoUatRecorder.RequireProductionAcceptance(resigned))
            .Should().Throw<OneVideoUatFailedException>()
            .Where(ex => ex.Stage == OneVideoUatReceipt.StageAcceptor);
    }

    [Fact]
    public void RequireProductionAcceptance_accepts_real_engine_brother_accepted()
    {
        var w = AsRealEngineMode(BuildWitness());
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            notes: "love-you-brother", d: D, eExp: E, n: N);
        OneVideoUatRecorder.RequireProductionAcceptance(uat);
        OneVideoUatRecorder.Verify(uat, E, N).Should().BeTrue();
        uat.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeRealEngine);
        uat.AcceptorId.Should().Be(OneVideoUatReceipt.AcceptorBrother);
        uat.Decision.Should().Be(OneVideoUatReceipt.DecisionAccepted);
    }

    [Fact]
    public void Locked_uat_axis_constants_pin_T7_N1_F1()
    {
        OneVideoUatReceipt.UatStoryAxisTag.Should().Be("T7-krishna-arjuna");
        OneVideoUatReceipt.UatNativityAxisTag.Should().Be("N1-telugu");
        OneVideoUatReceipt.UatFormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        OneVideoUatReceipt.AcceptorBrother.Should().Be("brother");
        OneVideoUatReceipt.DecisionAccepted.Should().Be("accepted");
        OneVideoUatReceipt.DecisionRejected.Should().Be("rejected");
    }

    [Fact]
    public void Uat_end_to_end_pin_under_T7_N1_F1()
    {
        var w = BuildWitness();
        var uat = OneVideoUatRecorder.Record(
            w, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            "end-to-end-pin", D, E, N);
        uat.StoryAxisTag.Should().Be("T7-krishna-arjuna");
        uat.NativityAxisTag.Should().Be("N1-telugu");
        uat.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        uat.WitnessHashBlake2b.Should().Be(w.WitnessHashBlake2b);
        OneVideoUatRecorder.Verify(uat, E, N).Should().BeTrue();
    }
}
