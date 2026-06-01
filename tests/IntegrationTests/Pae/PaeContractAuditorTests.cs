// Bharat Cinema OS - PAE - PaeContractAuditor tests.
//
// Coverage:
//   Declaration signer:
//     * Assemble + Sign + Verify round-trip.
//     * Stable hash across identical inputs.
//     * Tampered field breaks verify.
//     * Refusals: empty jobId / role / expected-request / utc.
//   Receipt signer:
//     * Sign + Verify round-trip via auditor output.
//     * Tampered attestation breaks verify.
//   Auditor real-performance path:
//     * Humanoid + full declaration -> all 8 true, tag real-performance.
//     * Manifest+script byte-replay produces byte-identical receipt.
//     * Different seed -> different receipt hash.
//   Auditor refusals (no quiet downgrade):
//     * Unverified manifest.
//     * Script bytes hash != manifest script hash.
//     * Unverified declaration.
//     * JobId / Role / ExpectedRequestHash mismatch.
//     * Each scene-side attestation missing throws with that name.
//     * PropStatic without acceptSlideshow throws on "act".
//   Auditor forced-slideshow path (operator explicit accept):
//     * Missing env-react hash + acceptSlideshow=true -> slideshow receipt.
//     * PropStatic + acceptSlideshow=true -> slideshow receipt,
//       FailedAttestation="act", AttestActRigged=false.
//   Archetype dispatch:
//     * Quadruped + Bird produce walk=true.
//     * ReptileShell produces walk=false (not locomotion-capable in the
//       Pae-side walk attestation; reptile is biomechanically present
//       but the PAE auditor only credits Humanoid/Quad/Bird with walk).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Contract-Auditor")]
public sealed class PaeContractAuditorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";

    // 64-char hex placeholders standing in for real upstream guard hashes.
    private const string EnvHash    = "11111111111111111111111111111111111111111111111111111111111111aa";
    private const string CameraHash = "22222222222222222222222222222222222222222222222222222222222222bb";
    private const string BgmHash    = "33333333333333333333333333333333333333333333333333333333333333cc";
    private const string VfxHash    = "44444444444444444444444444444444444444444444444444444444444444dd";

    private static EngineEmission EmitSigned(
        ArchetypeKind kind = ArchetypeKind.Humanoid,
        string role = "krishna",
        long seed = 42,
        string jobId = "job_pae_contract")
    {
        var req = AssetRequestSigner.Sign(
            AssetRequestSigner.Assemble(jobId, kind, role, "n01telugu", "stylehash", seed, FixedUtcIso),
            D, E, N);
        return ProceduralAssetEngine.Emit(req, D, E, N);
    }

    private static PaeContractDeclaration SignedDeclaration(
        AssetManifest manifest,
        string jobId,
        string envHash = EnvHash,
        string cameraHash = CameraHash,
        string bgmHash = BgmHash,
        string vfxHash = VfxHash)
    {
        var d = PaeContractDeclarationSigner.Assemble(
            jobId, manifest.Role, manifest.RequestHashBlake2b,
            envHash, cameraHash, bgmHash, vfxHash, FixedUtcIso);
        return PaeContractDeclarationSigner.Sign(d, D, E, N);
    }

    // ---- declaration signer ----

    [Fact]
    public void Declaration_Sign_Then_Verify_Round_Trips()
    {
        var emission = EmitSigned();
        var signed = SignedDeclaration(emission.Manifest, "job_pae_contract");
        signed.DeclarationHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        PaeContractDeclarationSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Declaration_Stable_Hash_For_Same_Inputs()
    {
        var emission = EmitSigned();
        var a = SignedDeclaration(emission.Manifest, "job_pae_contract");
        var b = SignedDeclaration(emission.Manifest, "job_pae_contract");
        a.DeclarationHashBlake2b.Should().Be(b.DeclarationHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Declaration_Tampered_Env_Hash_Breaks_Verify()
    {
        var emission = EmitSigned();
        var signed = SignedDeclaration(emission.Manifest, "job_pae_contract");
        var tampered = signed with { EnvReactGuardHashBlake2b = new string('e', 64) };
        PaeContractDeclarationSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Theory]
    [InlineData("", "krishna", "abc", "2026-05-04T12:00:00Z", "job-id-empty")]
    [InlineData("job_x", "", "abc", "2026-05-04T12:00:00Z", "role-empty")]
    [InlineData("job_x", "krishna", "", "2026-05-04T12:00:00Z", "expected-request-hash-empty")]
    [InlineData("job_x", "krishna", "abc", "", "utc-empty")]
    public void Declaration_Assemble_Refuses_Empty_Fields(string job, string role, string req, string utc, string slug)
    {
        Action a = () => PaeContractDeclarationSigner.Assemble(
            job, role, req, EnvHash, CameraHash, BgmHash, VfxHash, utc);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("rcos.contract.declaration|" + slug);
    }

    // ---- auditor real-performance path ----

    [Fact]
    public void Auditor_Humanoid_With_Full_Declaration_Emits_Real_Performance_Receipt()
    {
        var emission = EmitSigned();
        var decl = SignedDeclaration(emission.Manifest, "job_pae_contract");

        var receipt = PaeContractAuditor.Audit(
            emission.Manifest, emission.PythonScript, decl,
            jobId: "job_pae_contract", utcIso: FixedUtcIso,
            D, E, N);

        receipt.ContractTag.Should().Be(PaeContractReceipt.TagRealPerformance);
        receipt.AttestActRigged.Should().BeTrue();
        receipt.AttestWalkRealPose.Should().BeTrue();
        receipt.AttestReactEmotional.Should().BeTrue();
        receipt.AttestLipsyncPhoneme.Should().BeTrue();
        receipt.AttestEnvReact.Should().BeTrue();
        receipt.AttestCameraIntent.Should().BeTrue();
        receipt.AttestBgmAdaptive.Should().BeTrue();
        receipt.AttestVfxContextual.Should().BeTrue();
        receipt.FailedAttestation.Should().BeEmpty();
        receipt.Pass.Should().BeTrue();
        receipt.RequestHashBlake2b.Should().Be(emission.Manifest.RequestHashBlake2b);
        receipt.DeclarationHashBlake2b.Should().Be(decl.DeclarationHashBlake2b);
        receipt.EmittedScriptHashBlake2b.Should().Be(emission.Manifest.EmittedScriptHashBlake2b);
        PaeContractReceiptSigner.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Auditor_Byte_Identical_Replay_For_Same_Inputs()
    {
        var em = EmitSigned();
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        var a = PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        var b = PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        a.AuditHashBlake2b.Should().Be(b.AuditHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Auditor_Different_Seed_Yields_Different_Receipt_Hash()
    {
        var e1 = EmitSigned(seed: 1);
        var e2 = EmitSigned(seed: 2);
        var d1 = SignedDeclaration(e1.Manifest, "job_pae_contract");
        var d2 = SignedDeclaration(e2.Manifest, "job_pae_contract");
        var r1 = PaeContractAuditor.Audit(e1.Manifest, e1.PythonScript, d1, "job_pae_contract", FixedUtcIso, D, E, N);
        var r2 = PaeContractAuditor.Audit(e2.Manifest, e2.PythonScript, d2, "job_pae_contract", FixedUtcIso, D, E, N);
        r1.AuditHashBlake2b.Should().NotBe(r2.AuditHashBlake2b);
    }

    [Fact]
    public void Auditor_Tampered_Receipt_Breaks_Verify()
    {
        var em = EmitSigned();
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        var r = PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        var tampered = r with { AttestActRigged = false };
        PaeContractReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    // ---- auditor refusals (no quiet downgrade) ----

    [Fact]
    public void Auditor_Refuses_Unverified_Manifest()
    {
        var em = EmitSigned();
        var tamperedManifest = em.Manifest with { Role = "different" };
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        Action a = () => PaeContractAuditor.Audit(tamperedManifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.contract|manifest-unverified");
    }

    [Fact]
    public void Auditor_Refuses_Script_Hash_Mismatch()
    {
        var em = EmitSigned();
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript + "\n# tampered", decl, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.contract|script-hash-mismatch");
    }

    [Fact]
    public void Auditor_Refuses_Unverified_Declaration()
    {
        var em = EmitSigned();
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        var tampered = decl with { EnvReactGuardHashBlake2b = new string('f', 64) };
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript, tampered, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.contract|declaration-unverified");
    }

    [Fact]
    public void Auditor_Refuses_Declaration_JobId_Mismatch()
    {
        var em = EmitSigned(jobId: "job_a");
        var decl = SignedDeclaration(em.Manifest, "job_a");
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_b", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.contract|declaration-job-id-mismatch");
    }

    [Fact]
    public void Auditor_Refuses_Declaration_Role_Mismatch()
    {
        var em = EmitSigned(role: "krishna");
        // Build a declaration with a different role but valid signature.
        var draft = PaeContractDeclarationSigner.Assemble(
            "job_pae_contract", "arjuna", em.Manifest.RequestHashBlake2b,
            EnvHash, CameraHash, BgmHash, VfxHash, FixedUtcIso);
        var signed = PaeContractDeclarationSigner.Sign(draft, D, E, N);
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript, signed, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.contract|declaration-role-mismatch");
    }

    [Fact]
    public void Auditor_Refuses_Declaration_Request_Hash_Mismatch()
    {
        var em = EmitSigned();
        var draft = PaeContractDeclarationSigner.Assemble(
            "job_pae_contract", em.Manifest.Role,
            new string('0', 64),  // wrong request hash
            EnvHash, CameraHash, BgmHash, VfxHash, FixedUtcIso);
        var signed = PaeContractDeclarationSigner.Sign(draft, D, E, N);
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript, signed, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("rcos.contract|declaration-request-hash-mismatch");
    }

    [Theory]
    [InlineData("env",    "env-react")]
    [InlineData("camera", "camera-intent")]
    [InlineData("bgm",    "bgm-adaptive")]
    [InlineData("vfx",    "vfx-contextual")]
    public void Auditor_Refuses_When_Scene_Side_Attestation_Missing(string axis, string slug)
    {
        var em = EmitSigned();
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract",
            envHash:    axis == "env"    ? "" : EnvHash,
            cameraHash: axis == "camera" ? "" : CameraHash,
            bgmHash:    axis == "bgm"    ? "" : BgmHash,
            vfxHash:    axis == "vfx"    ? "" : VfxHash);
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("rcos.contract|attestation-false|attestation=" + slug);
    }

    [Fact]
    public void Auditor_Refuses_PropStatic_Without_AcceptSlideshow_On_Act_Attestation()
    {
        var em = EmitSigned(kind: ArchetypeKind.PropStatic, role: "vase");
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("rcos.contract|attestation-false|attestation=act");
    }

    // ---- auditor forced-slideshow path ----

    [Fact]
    public void Auditor_Forced_Slideshow_When_Missing_Scene_Side_And_AcceptSlideshow()
    {
        var em = EmitSigned();
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract", envHash: "");
        var receipt = PaeContractAuditor.Audit(
            em.Manifest, em.PythonScript, decl,
            "job_pae_contract", FixedUtcIso, D, E, N,
            acceptSlideshow: true);
        receipt.ContractTag.Should().Be(PaeContractReceipt.TagSlideshow);
        receipt.Pass.Should().BeTrue();
        receipt.FailedAttestation.Should().Be("env-react");
        receipt.AttestEnvReact.Should().BeFalse();
        receipt.AttestActRigged.Should().BeTrue();  // asset still owns act
        PaeContractReceiptSigner.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Auditor_Forced_Slideshow_For_PropStatic_When_AcceptSlideshow()
    {
        var em = EmitSigned(kind: ArchetypeKind.PropStatic, role: "vase");
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        var receipt = PaeContractAuditor.Audit(
            em.Manifest, em.PythonScript, decl,
            "job_pae_contract", FixedUtcIso, D, E, N,
            acceptSlideshow: true);
        receipt.ContractTag.Should().Be(PaeContractReceipt.TagSlideshow);
        receipt.Pass.Should().BeTrue();
        receipt.FailedAttestation.Should().Be("act");
        receipt.AttestActRigged.Should().BeFalse();
        receipt.AttestWalkRealPose.Should().BeFalse();
        receipt.AttestReactEmotional.Should().BeFalse();
        receipt.AttestLipsyncPhoneme.Should().BeFalse();
        receipt.AttestEnvReact.Should().BeTrue();   // operator declared
        PaeContractReceiptSigner.Verify(receipt, E, N).Should().BeTrue();
    }

    // ---- archetype dispatch ----

    [Theory]
    [InlineData(ArchetypeKind.Humanoid)]
    [InlineData(ArchetypeKind.QuadrupedMammal)]
    [InlineData(ArchetypeKind.Bird)]
    public void Auditor_Locomotion_Capable_Archetypes_Pass_Walk(ArchetypeKind kind)
    {
        var em = EmitSigned(kind: kind, role: "x");
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        var receipt = PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        receipt.AttestWalkRealPose.Should().BeTrue();
        receipt.ContractTag.Should().Be(PaeContractReceipt.TagRealPerformance);
    }

    [Fact]
    public void Auditor_ReptileShell_Fails_Walk_Without_Slideshow()
    {
        var em = EmitSigned(kind: ArchetypeKind.ReptileShell, role: "tortoise");
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        Action a = () => PaeContractAuditor.Audit(em.Manifest, em.PythonScript, decl, "job_pae_contract", FixedUtcIso, D, E, N);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("rcos.contract|attestation-false|attestation=walk");
    }

    [Fact]
    public void Auditor_ReptileShell_AcceptSlideshow_Records_Walk_Failure()
    {
        var em = EmitSigned(kind: ArchetypeKind.ReptileShell, role: "tortoise");
        var decl = SignedDeclaration(em.Manifest, "job_pae_contract");
        var receipt = PaeContractAuditor.Audit(
            em.Manifest, em.PythonScript, decl,
            "job_pae_contract", FixedUtcIso, D, E, N,
            acceptSlideshow: true);
        receipt.ContractTag.Should().Be(PaeContractReceipt.TagSlideshow);
        receipt.FailedAttestation.Should().Be("walk");
        receipt.AttestActRigged.Should().BeTrue();
        receipt.AttestWalkRealPose.Should().BeFalse();
        receipt.AttestReactEmotional.Should().BeTrue();
        receipt.AttestLipsyncPhoneme.Should().BeTrue();
    }
}
