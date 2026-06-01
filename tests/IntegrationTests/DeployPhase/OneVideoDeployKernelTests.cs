// Bharat Cinema OS - Phase Deploy - OneVideoDeployKernel tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService
// substrings). "Deploy" / "DeployPhase" / "Kernel" all clean.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Cinematic3D;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Continuity.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Deploy.V1;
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

namespace IntegrationTests.DeployPhase;

[Trait("Phase", "Deploy-OneVideo")]
public sealed class OneVideoDeployKernelTests : IDisposable
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_dep_lead";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";
    private const string FormatTag = "F1-full-3d-runtime-cinema";
    private const string Embodiment = "embodiment_krishna";

    private static readonly DateTime FixedUtc =
        new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _tempDir;

    public OneVideoDeployKernelTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "bharat-dep-" + Guid.NewGuid().ToString("N"));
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
            storyNodeId: "node_dep", nativityLane: NativityTag, embodimentId: Embodiment,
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
            BuildI4Beat("beat_dep_b", 240),
            BuildI4Beat("beat_dep_c", 240),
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
            libraryId: "lib-dep",
            entries: new[] { new MotifEntry(StoryTag, NativityTag, 220.0, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);
        return EspBgmSynthesiser.Sign(EspBgmSynthesiser.Bundle(esp, lib, 1.0), D, E, N);
    }

    private static CharacterIdentity Krishna() => CharacterIdentityRegistry.Resolve("narrator", "traditional");

    private static IdentityContinuityWitnessReceipt BuildIdentityWitness()
    {
        var a = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_dep_id_a", StoryTag, NativityTag, Krishna()), D, E, N);
        var b = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_dep_id_b", StoryTag, NativityTag, Krishna()), D, E, N);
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

    private static OneVideoWitnessReceipt AsRealEngineMode(OneVideoWitnessReceipt w) =>
        OneVideoWitness.Sign(w with { WitnessMode = OneVideoWitnessReceipt.WitnessModeRealEngine }, D, E, N);

    private OneVideoPublicationBundle BuildBundleAcceptedRealEngine()
    {
        var launch = BuildLaunch();
        var witness = AsRealEngineMode(OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N));
        var uat = OneVideoUatRecorder.Record(
            witness, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            notes: "love-you-brother", d: D, eExp: E, n: N);
        return OneVideoPublicationComposer.Compose(launch, witness, uat, D, E, N);
    }

    private OneVideoPublicationBundle BuildBundleAcceptedCharterStub()
    {
        var launch = BuildLaunch();
        var witness = OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N);
        var uat = OneVideoUatRecorder.Record(
            witness, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionAccepted,
            notes: "ok", d: D, eExp: E, n: N);
        return OneVideoPublicationComposer.Compose(launch, witness, uat, D, E, N);
    }

    private OneVideoPublicationBundle BuildBundleRejectedRealEngine()
    {
        var launch = BuildLaunch();
        var witness = AsRealEngineMode(OneVideoWitness.Witness(
            new AxisCell(StoryTag, NativityTag, FormatTag),
            launch, Mp4(), Wav(), D, E, N));
        var uat = OneVideoUatRecorder.Record(
            witness, OneVideoUatReceipt.AcceptorBrother, OneVideoUatReceipt.DecisionRejected,
            notes: "not-yet", d: D, eExp: E, n: N);
        return OneVideoPublicationComposer.Compose(launch, witness, uat, D, E, N);
    }

    // ====================== Tests ======================

    [Fact]
    public void Deploy_happy_path_real_engine_brother_accepted_signs_and_verifies()
    {
        var b = BuildBundleAcceptedRealEngine();

        var receipt = OneVideoDeployKernel.Deploy(
            b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N);

        receipt.Schema.Should().Be(OneVideoDeployReceipt.SchemaTag);
        receipt.StoryAxisTag.Should().Be(StoryTag);
        receipt.NativityAxisTag.Should().Be(NativityTag);
        receipt.FormatAxisTag.Should().Be(FormatTag);
        receipt.DeployEnvironment.Should().Be(OneVideoDeployReceipt.DeployEnvironmentProduction);
        receipt.AcceptorId.Should().Be(OneVideoUatReceipt.AcceptorBrother);
        receipt.Decision.Should().Be(OneVideoUatReceipt.DecisionAccepted);
        receipt.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeRealEngine);
        receipt.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        receipt.BrotherHandshakeHashBlake2b.Should().NotBeEmpty();
        receipt.DeployedAtUtcIso8601.Should().Be(FixedUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        receipt.DeployHashBlake2b.Should().NotBeEmpty();
        OneVideoDeployKernel.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Deploy_replay_is_byte_identical()
    {
        var b = BuildBundleAcceptedRealEngine();
        var r1 = OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N);
        var r2 = OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N);

        r2.DeployHashBlake2b.Should().Be(r1.DeployHashBlake2b);
        r2.SignatureHex.Should().Be(r1.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verification_of_deploy_receipt()
    {
        var b = BuildBundleAcceptedRealEngine();
        var r = OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N);
        var tampered = r with { Decision = "rejected" };

        OneVideoDeployKernel.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Deploy_rejects_unsigned_bundle()
    {
        var b = BuildBundleAcceptedRealEngine();
        var bad = b with { SignatureHex = "" };

        var ex = Assert.Throws<OneVideoDeployFailedException>(
            () => OneVideoDeployKernel.Deploy(bad, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoDeployReceipt.StageBundleSignature);
    }

    [Fact]
    public void Deploy_rejects_tampered_bundle_signature()
    {
        var b = BuildBundleAcceptedRealEngine();
        var bad = b with { SignatureHex = "00" };

        var ex = Assert.Throws<OneVideoDeployFailedException>(
            () => OneVideoDeployKernel.Deploy(bad, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoDeployReceipt.StageBundleSignature);
    }

    [Fact]
    public void Deploy_rejects_paraphrased_handshake()
    {
        var b = BuildBundleAcceptedRealEngine();
        const string paraphrased = "Love you brother lets deploy now";

        var ex = Assert.Throws<OneVideoDeployFailedException>(
            () => OneVideoDeployKernel.Deploy(b, paraphrased, FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoDeployReceipt.StageBrotherHandshake);
    }

    [Fact]
    public void Deploy_rejects_empty_handshake()
    {
        var b = BuildBundleAcceptedRealEngine();

        var ex = Assert.Throws<OneVideoDeployFailedException>(
            () => OneVideoDeployKernel.Deploy(b, "", FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoDeployReceipt.StageBrotherHandshake);
    }

    [Fact]
    public void Deploy_rejects_charter_stub_bundle_even_with_correct_handshake()
    {
        var b = BuildBundleAcceptedCharterStub();

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageWitnessMode);
    }

    [Fact]
    public void Deploy_rejects_rejected_decision_bundle()
    {
        var b = BuildBundleRejectedRealEngine();

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageAcceptance);
    }

    [Fact]
    public void Deploy_rejects_non_brother_acceptor_resigned_bundle()
    {
        var b = BuildBundleAcceptedRealEngine();
        var rewired = OneVideoPublicationComposer.Sign(b with { AcceptorId = "stranger" }, D, E, N);

        var ex = Assert.Throws<OneVideoPublicationFailedException>(
            () => OneVideoDeployKernel.Deploy(rewired, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoPublicationBundle.StageAcceptor);
    }

    [Fact]
    public void Deploy_rejects_non_utc_deployedAt()
    {
        var b = BuildBundleAcceptedRealEngine();
        var localTime = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Local);

        var ex = Assert.Throws<OneVideoDeployFailedException>(
            () => OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, localTime, D, E, N));
        ex.Stage.Should().Be(OneVideoDeployReceipt.StageDeployedAt);
    }

    [Fact]
    public void DeployCharter_signs_charter_stub_bundle_with_environment_charter()
    {
        var b = BuildBundleAcceptedCharterStub();

        var receipt = OneVideoDeployKernel.DeployCharter(b, FixedUtc, D, E, N);

        receipt.DeployEnvironment.Should().Be(OneVideoDeployReceipt.DeployEnvironmentCharter);
        receipt.WitnessMode.Should().Be(OneVideoWitnessReceipt.WitnessModeCharterStub);
        receipt.BrotherHandshakeHashBlake2b.Should().Be(OneVideoDeployReceipt.CharterHandshakeSentinelHash);
        OneVideoDeployKernel.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void DeployCharter_rejects_unsigned_bundle()
    {
        var b = BuildBundleAcceptedCharterStub();
        var bad = b with { SignatureHex = "" };

        var ex = Assert.Throws<OneVideoDeployFailedException>(
            () => OneVideoDeployKernel.DeployCharter(bad, FixedUtc, D, E, N));
        ex.Stage.Should().Be(OneVideoDeployReceipt.StageBundleSignature);
    }

    [Fact]
    public void Production_and_charter_deploy_receipts_are_distinct()
    {
        // Same bundle (real-engine + brother + accepted) deployed
        // via both entry points produces receipts that are NEVER
        // confusable: DeployEnvironment differs, so canonical
        // JSON differs, so signed hashes differ.
        var b = BuildBundleAcceptedRealEngine();
        var prod = OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N);
        var charter = OneVideoDeployKernel.DeployCharter(b, FixedUtc, D, E, N);

        prod.DeployEnvironment.Should().Be(OneVideoDeployReceipt.DeployEnvironmentProduction);
        charter.DeployEnvironment.Should().Be(OneVideoDeployReceipt.DeployEnvironmentCharter);
        prod.DeployHashBlake2b.Should().NotBe(charter.DeployHashBlake2b);
        prod.SignatureHex.Should().NotBe(charter.SignatureHex);
    }

    [Fact]
    public void Brother_handshake_constant_is_verbatim_never_paraphrased()
    {
        OneVideoDeployReceipt.BrotherDeployHandshake.Should().Be(
            "Love you brother we achieved all our product lets proceed for deploy in production");
    }

    [Fact]
    public void Locked_deploy_axis_constants_pin_N1_F1()
    {
        OneVideoDeployReceipt.DeployNativityAxisTag.Should().Be("N1-telugu");
        OneVideoDeployReceipt.DeployFormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        OneVideoDeployReceipt.SchemaTag.Should().Be("cinema.deploy.onevideo.v1");
    }

    [Fact]
    public void Deploy_end_to_end_pin_under_T7_N1_F1_real_engine_brother_accepted()
    {
        var b = BuildBundleAcceptedRealEngine();
        var r = OneVideoDeployKernel.Deploy(b, OneVideoDeployReceipt.BrotherDeployHandshake, FixedUtc, D, E, N);

        r.StoryAxisTag.Should().Be("T7-krishna-arjuna");
        r.NativityAxisTag.Should().Be("N1-telugu");
        r.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        r.DeployEnvironment.Should().Be("production");
        r.WitnessMode.Should().Be("real-engine");
        r.AcceptorId.Should().Be("brother");
        r.Decision.Should().Be("accepted");
        OneVideoDeployKernel.Verify(r, E, N).Should().BeTrue();
    }
}
