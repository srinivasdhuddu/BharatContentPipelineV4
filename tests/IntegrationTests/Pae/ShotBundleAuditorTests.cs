// Bharat Cinema OS - PAE - ShotBundleAuditor §3.6 tests.
//
// Coverage:
//   Happy path:
//     * Two real ProceduralAssetEngine emissions (hero+ally) + signed
//       MaterialBinding bound to hero's request hash + signed
//       SceneSpec referencing the binding hash, with both characters
//       in scene blocking -> Audit returns Pass=true receipt.
//     * Verify(true) on the returned receipt.
//     * Byte-identical replay (same inputs -> same BundleHash + Sig).
//   Refusals (no quiet downgrade):
//     * Empty manifest list -> manifests-empty.
//     * Empty jobId / utc -> job-id-empty / utc-empty.
//     * Tampered manifest -> manifest-unverified|index=...
//     * Tampered binding -> binding-unverified.
//     * Tampered scene -> scene-unverified.
//     * Scene references a different binding hash -> scene-binding-mismatch.
//     * Binding RequestHash unknown to manifests -> binding-asset-orphan.
//     * Scene character references unknown asset hash -> scene-character-orphan.
//   Reason-trace echoes "rcos.shot" namespace on every refusal.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Shot-Bundle-Auditor")]
public sealed class ShotBundleAuditorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Utc = "2026-05-04T12:00:00Z";
    private const string PlanHash =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private static EngineEmission EmitSigned(string role, long seed)
    {
        var req = AssetRequestSigner.Sign(
            AssetRequestSigner.Assemble(
                "job_shot_bundle", ArchetypeKind.Humanoid, role,
                "n01telugu", "stylehash", seed, Utc),
            D, E, N);
        return ProceduralAssetEngine.Emit(req, D, E, N);
    }

    private static MaterialBinding SignedBinding(string requestHash)
    {
        var draft = MaterialBindingSigner.Assemble(
            requestHash, MaterialPacketId.TeluguPainterlyN1, Utc);
        return MaterialBindingSigner.Sign(draft, D, E, N);
    }

    private static SceneSpec SignedScene(
        string materialBindingHash,
        string heroRequestHash,
        string allyRequestHash,
        string shotId = "shot-001")
    {
        var input = new SceneInput(
            PlanHashBlake2b: PlanHash,
            ShotId: shotId,
            Environment: EnvironmentArchetypeId.VillageSquare,
            MaterialBindingHashBlake2b: materialBindingHash,
            Blocking: new[]
            {
                new SceneBlocking("hero", heroRequestHash, 0, 0, 0),
                new SceneBlocking("ally", allyRequestHash, 120, 80, 90),
            },
            FocalRole: "hero",
            AttentionIntensity: 40,
            PropSeed: 17,
            CreatedUtcIso: Utc);
        return SceneComposer.Compose(input, D, E, N);
    }

    private sealed record Bundle(
        EngineEmission Hero,
        EngineEmission Ally,
        MaterialBinding Binding,
        SceneSpec Scene);

    private static Bundle BuildBundle()
    {
        var hero = EmitSigned("krishna", 42);
        var ally = EmitSigned("balarama", 43);
        var binding = SignedBinding(hero.Manifest.RequestHashBlake2b);
        var scene = SignedScene(
            binding.BindingHashBlake2b,
            hero.Manifest.RequestHashBlake2b,
            ally.Manifest.RequestHashBlake2b);
        return new Bundle(hero, ally, binding, scene);
    }

    // ----- happy path -----

    [Fact]
    public void Audit_ClosedGraph_ReturnsSignedReceipt()
    {
        var b = BuildBundle();
        var receipt = ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);

        receipt.Pass.Should().BeTrue();
        receipt.Schema.Should().Be(ShotBundleReceipt.SchemaTag);
        receipt.JobId.Should().Be("job_shot_bundle");
        receipt.ShotId.Should().Be("shot-001");
        receipt.PlanHashBlake2b.Should().Be(PlanHash);
        receipt.SceneHashBlake2b.Should().Be(b.Scene.SceneHashBlake2b);
        receipt.MaterialBindingHashBlake2b.Should().Be(b.Binding.BindingHashBlake2b);
        receipt.FocalAssetRequestHashBlake2b.Should().Be(b.Hero.Manifest.RequestHashBlake2b);
        receipt.ManifestCount.Should().Be(2);
        receipt.CharacterCount.Should().Be(2);
        receipt.BundleHashBlake2b.Should().NotBeNullOrEmpty();
        receipt.SignatureHex.Should().NotBeNullOrEmpty();
        receipt.Reason.Should().Contain("rcos.shot");
        receipt.Reason.Should().Contain("closed-graph");
    }

    [Fact]
    public void Audit_VerifyRoundTrips()
    {
        var b = BuildBundle();
        var receipt = ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        ShotBundleAuditor.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Audit_IsByteIdenticalAcrossReplays()
    {
        var b = BuildBundle();
        var r1 = ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        var r2 = ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        r1.BundleHashBlake2b.Should().Be(r2.BundleHashBlake2b);
        r1.SignatureHex.Should().Be(r2.SignatureHex);
    }

    [Fact]
    public void Verify_TamperedPass_ReturnsFalse()
    {
        var b = BuildBundle();
        var receipt = ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        var tampered = receipt with { Pass = false };
        ShotBundleAuditor.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_EmptyHash_ReturnsFalse()
    {
        var b = BuildBundle();
        var receipt = ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        ShotBundleAuditor.Verify(receipt with { BundleHashBlake2b = "" }, E, N).Should().BeFalse();
        ShotBundleAuditor.Verify(receipt with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    // ----- refusals -----

    [Fact]
    public void Audit_EmptyManifestList_Refuses()
    {
        var b = BuildBundle();
        Action act = () => ShotBundleAuditor.Audit(
            Array.Empty<AssetManifest>(),
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*manifests-empty*");
    }

    [Fact]
    public void Audit_EmptyJobId_Refuses()
    {
        var b = BuildBundle();
        Action act = () => ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*job-id-empty*");
    }

    [Fact]
    public void Audit_EmptyUtc_Refuses()
    {
        var b = BuildBundle();
        Action act = () => ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", "", D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*utc-empty*");
    }

    [Fact]
    public void Audit_TamperedManifest_Refuses()
    {
        var b = BuildBundle();
        var tamperedHero = b.Hero.Manifest with { Role = "imposter" };
        Action act = () => ShotBundleAuditor.Audit(
            new[] { tamperedHero, b.Ally.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*manifest-unverified*index=0*");
    }

    [Fact]
    public void Audit_TamperedBinding_Refuses()
    {
        var b = BuildBundle();
        var tamperedBinding = b.Binding with { PacketName = "imposter" };
        Action act = () => ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            tamperedBinding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*binding-unverified*");
    }

    [Fact]
    public void Audit_TamperedScene_Refuses()
    {
        var b = BuildBundle();
        var tamperedScene = b.Scene with { ShotId = "shot-imposter" };
        Action act = () => ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, tamperedScene, "job_shot_bundle", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*scene-unverified*");
    }

    [Fact]
    public void Audit_SceneBindingMismatch_Refuses()
    {
        var b = BuildBundle();
        // Build a DIFFERENT binding (different request hash) to get a
        // different BindingHash, then sign a scene against it. The scene
        // must still verify on its own, but its binding-hash will not
        // match the binding we pass into Audit.
        var otherBinding = SignedBinding(b.Ally.Manifest.RequestHashBlake2b);
        var sceneAgainstOther = SignedScene(
            otherBinding.BindingHashBlake2b,
            b.Hero.Manifest.RequestHashBlake2b,
            b.Ally.Manifest.RequestHashBlake2b);

        Action act = () => ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest, b.Ally.Manifest },
            b.Binding, sceneAgainstOther, "job_shot_bundle", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*scene-binding-mismatch*");
    }

    [Fact]
    public void Audit_BindingAssetOrphan_Refuses()
    {
        var b = BuildBundle();
        // Hero is the focal asset for the binding, but we omit hero from
        // the manifest list. The binding's RequestHash is now an orphan.
        // To keep the scene verifying, the scene still references hero by
        // hash — that triggers character-orphan first, so we need a
        // scene where ONLY ally appears, but the binding still targets
        // hero's request hash.
        var sceneAllyOnly = SceneComposer.Compose(new SceneInput(
            PlanHashBlake2b: PlanHash,
            ShotId: "shot-001",
            Environment: EnvironmentArchetypeId.VillageSquare,
            MaterialBindingHashBlake2b: b.Binding.BindingHashBlake2b,
            Blocking: new[]
            {
                new SceneBlocking("ally", b.Ally.Manifest.RequestHashBlake2b, 0, 0, 0),
            },
            FocalRole: "ally",
            AttentionIntensity: 40,
            PropSeed: 17,
            CreatedUtcIso: Utc), D, E, N);

        Action act = () => ShotBundleAuditor.Audit(
            new[] { b.Ally.Manifest },
            b.Binding, sceneAllyOnly, "job_shot_bundle", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*binding-asset-orphan*");
    }

    [Fact]
    public void Audit_SceneCharacterOrphan_Refuses()
    {
        var b = BuildBundle();
        // Pass only hero's manifest; the scene still references ally.
        Action act = () => ShotBundleAuditor.Audit(
            new[] { b.Hero.Manifest },
            b.Binding, b.Scene, "job_shot_bundle", Utc, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot*scene-character-orphan*role=ally*");
    }
}
