// P1.13 — Tests for KrishnaIdentityRig + KrishnaIdentityManifestReceipt
// + lint that pins stay frozen in FirstMovieReferenceFaces.cs and the
// runbook. Reason-trace Ns: cinema.prelaunch.krishna-identity.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Identity;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.KrishnaIdentity;

[Trait("Phase", "Prelaunch-P1.13-KrishnaIdentity")]
public sealed class KrishnaIdentityRigTests
{
    public const string Ns = "cinema.prelaunch.krishna-identity";

    // Charter triple
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Identity matrix ──────────────────────────

    [Fact(DisplayName = Ns + " | exactly 15 identity axes pinned")]
    public void Has_15_Axes()
    {
        KrishnaIdentityRig.Axes.Length.Should().Be(15);
        KrishnaIdentityRig.CanonicalAxisNames.Length.Should().Be(15);
    }

    [Fact(DisplayName = Ns + " | every locked axis is in the table (no orphans)")]
    public void Locked_Axes_All_Present()
    {
        var expected = new[]
        {
            "BlendPath", "CharacterId",
            "FaceIdMode", "IPAdapterModel", "IdentityLockMode",
            "LoraFileName", "LoraStrength",
            "PromptOpening", "PromptSignature",
            "RefFace.arjuna", "RefFace.krishna", "RefFace.narrator",
            "ReferenceFacesRoot", "ReferenceFileName", "RigRoot",
        };
        var actual = KrishnaIdentityRig.Axes.Select(a => a.Name)
                       .OrderBy(n => n, StringComparer.Ordinal);
        actual.Should().Equal(expected.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact(DisplayName = Ns + " | primary CharacterId is krishna")]
    public void CharacterId_Pin()
    {
        KrishnaIdentityRig.CharacterId.Should().Be("krishna");
        KrishnaIdentityRig.For("CharacterId").Value.Should().Be("krishna");
    }

    [Fact(DisplayName = Ns + " | reference filename pinned to krishna.png")]
    public void ReferenceFileName_Pin()
    {
        KrishnaIdentityRig.ReferenceFileName.Should().Be("krishna.png");
        KrishnaIdentityRig.For("ReferenceFileName").Value.Should().Be("krishna.png");
    }

    [Fact(DisplayName = Ns + " | Krishna prompt opening + signature phrases pinned")]
    public void Prompt_Pin()
    {
        KrishnaIdentityRig.PromptOpening.Should().StartWith("young Lord Krishna, soft cobalt-blue skin");
        KrishnaIdentityRig.PromptSignature.Should().Be("peacock feather");
    }

    [Fact(DisplayName = Ns + " | Indian-painterly LoRA pinned + strength 0.55")]
    public void Lora_Pin()
    {
        KrishnaIdentityRig.LoraFileName.Should().Be("indian_painterly_v1.safetensors");
        KrishnaIdentityRig.LoraStrength.Should().Be(0.55);
        KrishnaIdentityRig.LoraStrengthText.Should().Be("0.55");
    }

    [Fact(DisplayName = Ns + " | IPAdapter-FaceID PLUS V2 is the identity-lock mode")]
    public void IPAdapter_Pin()
    {
        KrishnaIdentityRig.IPAdapterModel.Should().Be("ip-adapter-faceid-plusv2_sd15.bin");
        KrishnaIdentityRig.FaceIdMode.Should().Be("IPAdapter-FaceID PLUS V2");
        KrishnaIdentityRig.IdentityLockMode.Should().Contain("IPAdapter-FaceID");
    }

    [Fact(DisplayName = Ns + " | reference-face roster has exactly 3 characters Ordinal sorted")]
    public void RefFace_Roster()
    {
        var ids = KrishnaIdentityRig.ReferenceFaceRoster.Select(e => e.CharacterId).ToArray();
        ids.Should().Equal(new[] { "arjuna", "krishna", "narrator" });
        ids.Should().BeInAscendingOrder(StringComparer.Ordinal);
        KrishnaIdentityRig.ReferenceFaceRoster
            .Single(e => e.CharacterId == "narrator").LoraFileName.Should().Be("<none>");
        KrishnaIdentityRig.ReferenceFaceRoster
            .Single(e => e.CharacterId == "narrator").LoraStrength.Should().Be(0.0);
    }

    [Fact(DisplayName = Ns + " | BlendPath + RigRoot + ReferenceFacesRoot pinned")]
    public void Path_Pins()
    {
        KrishnaIdentityRig.BlendPath.Should().Be("assets/rigs/krishna/v1/rig.blend");
        KrishnaIdentityRig.RigRoot.Should().Be("assets/rigs");
        KrishnaIdentityRig.ReferenceFacesRoot.Should().Be("/app/media/firstmovie/refs");
    }

    [Fact(DisplayName = Ns + " | unknown axis throws Ns-prefixed KeyNotFound")]
    public void Unknown_Axis_Throws()
    {
        Action act = () => KrishnaIdentityRig.For("DoesNotExist");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | CanonicalAxisNames is sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = KrishnaIdentityRig.CanonicalAxisNames
                       .OrderBy(n => n, StringComparer.Ordinal).ToArray();
        KrishnaIdentityRig.CanonicalAxisNames.Should().Equal(sorted);
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static KrishnaIdentityManifestReceipt DraftReceipt()
        => new(
            Schema:             KrishnaIdentityManifestReceipt.SchemaTag,
            AxisCount:          KrishnaIdentityRig.Axes.Length,
            Axes:               KrishnaIdentityRig.Axes
                                  .Select(a => new KrishnaIdentityAxisEntry(a.Name, a.Value, a.Source))
                                  .ToArray(),
            PublishedAtUtcIso:  "2026-05-14T00:00:00Z",
            OperatorId:         "ops-charter",
            ContentHashBlake2b: "",
            SignatureHex:       "");

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.krishna-identity.manifest.v1)")]
    public void Schema_Pinned()
        => KrishnaIdentityManifestReceipt.SchemaTag
              .Should().Be("cinema.krishna-identity.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.prelaunch.krishna-identity)")]
    public void Signer_Ns_Pinned()
        => KrishnaIdentityManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = KrishnaIdentityManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        KrishnaIdentityManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered AxisCount fails verify")]
    public void Tampered_Count_Fails_Verify()
    {
        var signed   = KrishnaIdentityManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var tampered = signed with { AxisCount = 99 };
        KrishnaIdentityManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | reordered Axes still verifies (Ordinal sort canonical)")]
    public void Reordered_Axes_Verifies()
    {
        var signed    = KrishnaIdentityManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var reordered = signed with { Axes = signed.Axes.Reverse().ToArray() };
        var resigned  = KrishnaIdentityManifestReceiptSigner.Sign(reordered, D, E, N);
        resigned.ContentHashBlake2b.Should().Be(signed.ContentHashBlake2b);
        resigned.SignatureHex      .Should().Be(signed.SignatureHex);
    }

    [Fact(DisplayName = Ns + " | tampered axis value fails verify")]
    public void Tampered_Value_Fails_Verify()
    {
        var signed = KrishnaIdentityManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var bad    = signed.Axes.Select(a =>
            a.Name == "PromptSignature" ? a with { Value = "lightning bolt" } : a).ToArray();
        var tampered = signed with { Axes = bad };
        KrishnaIdentityManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => KrishnaIdentityManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails_Verify()
        => KrishnaIdentityManifestReceiptSigner.Verify(DraftReceipt(), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => KrishnaIdentityManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = KrishnaIdentityManifestReceiptSigner.CanonicalJson(DraftReceipt());
        var b = KrishnaIdentityManifestReceiptSigner.CanonicalJson(DraftReceipt());
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | FirstMovieReferenceFaces.cs canon aligns with pinned axes")]
    public void ReferenceFaces_Cs_Aligned()
    {
        var path = Path.Combine(RepoRoot(),
            "src", "AssetFactoryService", "Services", "FirstMovie",
            "FirstMovieReferenceFaces.cs");
        File.Exists(path).Should().BeTrue(Ns + "|first-movie-ref-faces-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain("krishna.png",                Ns + "|ref-file-drift");
        text.Should().Contain("young Lord Krishna, soft cobalt-blue skin",
                                                            Ns + "|prompt-opening-drift");
        text.Should().Contain("peacock feather",            Ns + "|prompt-signature-drift");
        text.Should().Contain("indian_painterly_v1.safetensors",
                                                            Ns + "|lora-filename-drift");
        text.Should().Contain("0.55",                       Ns + "|lora-strength-drift");
        text.Should().Contain("arjuna.png",                 Ns + "|arjuna-ref-drift");
        text.Should().Contain("narrator.png",               Ns + "|narrator-ref-drift");
        text.Should().Contain("/app/media/firstmovie/refs", Ns + "|refs-root-drift");
    }

    [Fact(DisplayName = Ns + " | KRISHNA_IDENTITY_RUNBOOK.md exists + documents every axis + honest deferrals")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "KRISHNA_IDENTITY_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.krishna-identity.manifest.v1");
        text.Should().Contain("IPAdapter-FaceID");
        text.Should().Contain("Honest Deferrals");
        // Every axis name in runbook
        foreach (var name in KrishnaIdentityRig.CanonicalAxisNames)
        {
            text.Should().Contain(name, Ns + "|runbook-missing-axis-" + name);
        }
    }

    [Fact(DisplayName = Ns + " | runbook honestly flags greenfield .blend rig deferral")]
    public void Runbook_Flags_Blend_Deferral()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "KRISHNA_IDENTITY_RUNBOOK.md");
        var text = File.ReadAllText(path);
        text.Should().Contain("assets/rigs/krishna/v1/rig.blend");
        text.Should().Contain("does NOT exist");
        text.Should().Contain("brother lock p1.13 krishna rig done");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");
        return dir.FullName;
    }
}
