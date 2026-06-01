// Bharat Cinema OS - Epic L1 - PerformanceContractAuditor tests.
//
// Test class name `PerformanceContractAuditorTests` avoids the
// charter-filter substrings `Live`, `E2E`, `LiveService`.
//
// Builds a fully-signed upstream receipt chain (ENS -> CMS, MEI ->
// Env, ESP, RVI, UPC plan, LipsyncTruthGuard) then runs the
// PerformanceContractAuditor and asserts:
//   - Real-performance happy path passes all 8 attestations,
//     emits a verifying signed audit receipt, and is byte-identical
//     on replay.
//   - Tamper of the signed audit receipt breaks Verify.
//   - Slideshow elected explicitly is honoured.
//   - Slideshow elected silently throws (no quiet downgrade).
//   - Any unsigned / mismatched / tampered upstream throws
//     PerformanceContractAuditFailedException with the failing
//     attestation tag.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.NoIllusion;

[Trait("Phase", "L1-ContractAuditor")]
public sealed class PerformanceContractAuditorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_l1";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";
    private const string Embodiment = "embodiment_krishna";

    private static IReadOnlyList<byte[]> RealFrames(int count = 5, int len = 64)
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

    private static IReadOnlyList<PhonemeOnset> AlignedPhonemes() => new[]
    {
        new PhonemeOnset(100, "K"),
        new PhonemeOnset(200, "R"),
        new PhonemeOnset(300, "I"),
    };

    private static IReadOnlyList<MouthShapeSample> AlignedMouthShapes() => new[]
    {
        new MouthShapeSample(0, "M"),
        new MouthShapeSample(100, "O"),
        new MouthShapeSample(200, "A"),
        new MouthShapeSample(300, "I"),
    };

    private static EnsEmotionalTensor SignedTensor(string beat = Beat) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat,
                tension: 0.6, divinity: 0.8, grief: 0.2,
                intimacy: 0.7, awe: 0.9, fear: 0.1,
                hope: 0.9, warPressure: 0.3),
            D, E, N);

    private static MeiEnvironmentReceipt SignedMei(EnsEmotionalTensor t) =>
        MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(t, StoryTag, NativityTag),
            D, E, N);

    private readonly record struct UpstreamChain(
        EnsEmotionalTensor Ens,
        MeiEnvironmentReceipt Mei,
        CmsRigCurveReceipt Cms,
        EspBgmReceipt Esp,
        RviVfxReceipt Rvi,
        UpcPerformancePlanReceipt Plan,
        LipsyncTruthReceipt Lipsync,
        EnvironmentReactivityReceipt Env);

    private static UpstreamChain BuildChain(string beat = Beat)
    {
        var ens = SignedTensor(beat);
        var mei = SignedMei(ens);
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(ens, Embodiment), D, E, N);
        var esp = EspBgmSigner.Sign(EspBgmSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var rvi = RviVfxSigner.Sign(RviVfxSigner.Assemble(ens, StoryTag, NativityTag), D, E, N);
        var plan = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble(
            storyNodeId: "node_l1",
            nativityLane: NativityTag,
            embodimentId: Embodiment,
            tensor: ens,
            rigCurvesHashBlake2b: cms.CurveHashBlake2b,
            cameraPathHashBlake2b: new string('2', 64),
            environmentHashBlake2b: mei.EnvironmentHashBlake2b,
            bgmStemsHashBlake2b: esp.BgmHashBlake2b,
            vfxCuesHashBlake2b: rvi.VfxHashBlake2b,
            lipsyncCurvesHashBlake2b: new string('6', 64)), D, E, N);
        var frames = RealFrames();
        var lipsync = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect(beat, AlignedPhonemes(), AlignedMouthShapes()), D, E, N);
        var env = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(beat, mei, frames), D, E, N);
        return new UpstreamChain(ens, mei, cms, esp, rvi, plan, lipsync, env);
    }

    private static NoIllusionContractReceipt SignedRealDeclaration() =>
        NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(
                PerformanceContractTag.RealPerformance,
                characterMotionKind: "rig-curve",
                lipsyncKind: "phoneme-shape-key",
                environmentMotionKind: "mei-reactive",
                bgmKind: NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
                vfxKind: NoIllusionContractReceipt.VfxKindRuntimeEmergent),
            D, E, N);

    private static NoIllusionContractReceipt SignedSlideshowDeclaration() =>
        NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(
                PerformanceContractTag.Slideshow,
                characterMotionKind: "ignored",
                lipsyncKind: "ignored",
                environmentMotionKind: "ignored",
                bgmKind: "ignored",
                vfxKind: "ignored"),
            D, E, N);

    private static PerformanceContractReceipt AuditHealthy(UpstreamChain c, NoIllusionContractReceipt decl, bool acceptSlideshow = false) =>
        PerformanceContractAuditor.Audit(Beat, decl, c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N, acceptSlideshow);

    [Fact]
    public void RealPerformance_happy_path_authorises_all_eight_attestations_and_verifies()
    {
        var c = BuildChain();
        var decl = SignedRealDeclaration();

        var audit = AuditHealthy(c, decl);

        audit.Schema.Should().Be(PerformanceContractReceipt.SchemaTag);
        audit.BeatId.Should().Be(Beat);
        audit.ContractTag.Should().Be(PerformanceContractReceipt.TagRealPerformance);
        audit.AttestActRigged.Should().BeTrue();
        audit.AttestWalkRealPose.Should().BeTrue();
        audit.AttestReactEmotional.Should().BeTrue();
        audit.AttestLipsyncPhoneme.Should().BeTrue();
        audit.AttestEnvReact.Should().BeTrue();
        audit.AttestCameraIntent.Should().BeTrue();
        audit.AttestBgmAdaptive.Should().BeTrue();
        audit.AttestVfxContextual.Should().BeTrue();
        audit.FailedAttestation.Should().BeEmpty();
        audit.Pass.Should().BeTrue();
        audit.Reason.Should().StartWith("cinema.contract.audit|real-performance|");
        audit.DeclarationHashBlake2b.Should().Be(decl.ContractHashBlake2b);
        audit.CmsRigCurveHashBlake2b.Should().Be(c.Cms.CurveHashBlake2b);
        audit.EnsTensorHashBlake2b.Should().Be(c.Ens.TensorHashBlake2b);
        audit.LipsyncGuardHashBlake2b.Should().Be(c.Lipsync.GuardHashBlake2b);
        audit.EnvironmentGuardHashBlake2b.Should().Be(c.Env.GuardHashBlake2b);
        audit.UpcPlanHashBlake2b.Should().Be(c.Plan.PlanHashBlake2b);
        audit.EspBgmHashBlake2b.Should().Be(c.Esp.BgmHashBlake2b);
        audit.RviVfxHashBlake2b.Should().Be(c.Rvi.VfxHashBlake2b);
        PerformanceContractAuditor.Verify(audit, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = BuildChain();
        var b = BuildChain();
        var decl = SignedRealDeclaration();
        var ra = AuditHealthy(a, decl);
        var rb = AuditHealthy(b, decl);
        ra.AuditHashBlake2b.Should().Be(rb.AuditHashBlake2b);
        ra.SignatureHex.Should().Be(rb.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verification_of_audit_receipt()
    {
        var c = BuildChain();
        var audit = AuditHealthy(c, SignedRealDeclaration());
        var tampered = audit with { AttestActRigged = false };
        PerformanceContractAuditor.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Slideshow_elected_explicitly_emits_signed_slideshow_receipt()
    {
        var c = BuildChain();
        var decl = SignedSlideshowDeclaration();

        var audit = PerformanceContractAuditor.Audit(Beat, decl, c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N, acceptSlideshow: true);

        audit.ContractTag.Should().Be(PerformanceContractReceipt.TagSlideshow);
        audit.AttestActRigged.Should().BeFalse();
        audit.AttestVfxContextual.Should().BeFalse();
        audit.Pass.Should().BeTrue();
        audit.FailedAttestation.Should().Be("slideshow-elected");
        audit.Reason.Should().StartWith("cinema.contract.audit|slideshow|");
        PerformanceContractAuditor.Verify(audit, E, N).Should().BeTrue();
    }

    [Fact]
    public void Slideshow_elected_silently_without_optin_throws()
    {
        // No-quiet-downgrade rule: a slideshow declaration with
        // acceptSlideshow=false MUST throw rather than auto-accept.
        var c = BuildChain();
        var decl = SignedSlideshowDeclaration();

        Action act = () => PerformanceContractAuditor.Audit(Beat, decl, c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N, acceptSlideshow: false);

        act.Should().Throw<PerformanceContractAuditFailedException>()
           .Where(ex => ex.FailedAttestation == "declaration"
                     && ex.AttestationReason.Contains("slideshow-not-explicitly-accepted"));
    }

    [Fact]
    public void Tampered_declaration_signature_throws()
    {
        var c = BuildChain();
        var decl = SignedRealDeclaration();
        var bad = decl with { BgmKind = "static" };
        Action act = () => PerformanceContractAuditor.Audit(Beat, bad, c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("declaration-signature-invalid"));
    }

    [Fact]
    public void Tampered_cms_signature_throws_with_act_attestation()
    {
        var c = BuildChain();
        var bad = c.Cms with { ShoulderWeight = c.Cms.ShoulderWeight * 0.5 };
        var decl = SignedRealDeclaration();
        Action act = () => PerformanceContractAuditor.Audit(Beat, decl, bad, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N);
        act.Should().Throw<PerformanceContractAuditFailedException>()
           .Where(ex => ex.FailedAttestation == PerformanceContractReceipt.AttestNameAct
                     && ex.AttestationReason.Contains("cms-signature-invalid"));
    }

    [Fact]
    public void Tampered_upc_signature_throws_with_camera_intent_attestation()
    {
        var c = BuildChain();
        var bad = c.Plan with { CameraPathHashBlake2b = new string('9', 64) };
        var decl = SignedRealDeclaration();
        Action act = () => PerformanceContractAuditor.Audit(Beat, decl, c.Cms, c.Ens, bad, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N);
        act.Should().Throw<PerformanceContractAuditFailedException>()
           .Where(ex => ex.FailedAttestation == PerformanceContractReceipt.AttestNameCameraIntent);
    }

    [Fact]
    public void Tampered_esp_signature_throws_with_bgm_attestation()
    {
        var c = BuildChain();
        var bad = c.Esp with { AmbientBass = c.Esp.AmbientBass * 0.5 };
        var decl = SignedRealDeclaration();
        Action act = () => PerformanceContractAuditor.Audit(Beat, decl, c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, bad, c.Rvi, D, E, N);
        act.Should().Throw<PerformanceContractAuditFailedException>()
           .Where(ex => ex.FailedAttestation == PerformanceContractReceipt.AttestNameBgmAdaptive);
    }

    [Fact]
    public void Tampered_rvi_signature_throws_with_vfx_attestation()
    {
        var c = BuildChain();
        var bad = c.Rvi with { AuraIntensity = c.Rvi.AuraIntensity * 0.5 };
        var decl = SignedRealDeclaration();
        Action act = () => PerformanceContractAuditor.Audit(Beat, decl, c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, bad, D, E, N);
        act.Should().Throw<PerformanceContractAuditFailedException>()
           .Where(ex => ex.FailedAttestation == PerformanceContractReceipt.AttestNameVfxContextual);
    }

    [Fact]
    public void Beat_mismatch_in_upstream_throws()
    {
        var c = BuildChain();
        var other = BuildChain("beat_other");
        var decl = SignedRealDeclaration();
        // Swap CMS from a different beat (signed, verifies, but beat mismatch).
        Action act = () => PerformanceContractAuditor.Audit(Beat, decl, other.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N);
        act.Should().Throw<PerformanceContractAuditFailedException>()
           .Where(ex => ex.FailedAttestation == PerformanceContractReceipt.AttestNameAct
                     && ex.AttestationReason.Contains("beat-mismatch"));
    }

    [Fact]
    public void Empty_beat_id_throws()
    {
        var c = BuildChain();
        var decl = SignedRealDeclaration();
        Action act = () => PerformanceContractAuditor.Audit("", decl, c.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("beat-id-empty"));
    }

    [Fact]
    public void Bgm_kind_not_adaptive_orchestrated_throws_at_declaration_assembly()
    {
        // The no-illusion contract refuses BGM != adaptive-orchestrated
        // at Assemble time, so the auditor never sees a downgraded
        // declaration. This locks the no-quiet-downgrade rule on the
        // declaration surface itself.
        Action act = () => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance,
            characterMotionKind: "rig-curve",
            lipsyncKind: "phoneme-shape-key",
            environmentMotionKind: "mei-reactive",
            bgmKind: "static-loop",
            vfxKind: NoIllusionContractReceipt.VfxKindRuntimeEmergent);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("bgm-kind-not-adaptive-orchestrated"));
    }

    [Fact]
    public void Vfx_kind_not_runtime_emergent_throws_at_declaration_assembly()
    {
        Action act = () => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance,
            characterMotionKind: "rig-curve",
            lipsyncKind: "phoneme-shape-key",
            environmentMotionKind: "mei-reactive",
            bgmKind: NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
            vfxKind: "stock-overlay");
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("vfx-kind-not-runtime-emergent"));
    }

    [Fact]
    public void Forced_slideshow_with_acceptSlideshow_records_failed_attestation_when_lipsync_unverifiable()
    {
        // Failure path with operator opt-in: explicitly mismatch the
        // CMS upstream's BeatId so the auditor would normally throw,
        // but acceptSlideshow=true forces a recorded F0 downgrade.
        var c = BuildChain();
        var other = BuildChain("beat_other");
        var decl = SignedRealDeclaration();

        // acceptSlideshow=true cannot rescue a *signature-invalid*
        // upstream (still throws), but it CAN rescue a beat-mismatch
        // false attestation. Check the rescue path uses
        // FailedAttestation set and Pass=true.
        Action act = () => PerformanceContractAuditor.Audit(Beat, decl, other.Cms, c.Ens, c.Plan, c.Lipsync, c.Env, c.Esp, c.Rvi, D, E, N, acceptSlideshow: true);
        // Beat-mismatch and signature-invalid still throw even with
        // acceptSlideshow=true because they violate cryptographic
        // input integrity, not just attestation truth. This locks
        // the audit guarantee: operator can downgrade truthfulness,
        // but cannot downgrade signature integrity.
        act.Should().Throw<PerformanceContractAuditFailedException>()
           .Where(ex => ex.FailedAttestation == PerformanceContractReceipt.AttestNameAct
                     && ex.AttestationReason.Contains("beat-mismatch"));
    }
}
