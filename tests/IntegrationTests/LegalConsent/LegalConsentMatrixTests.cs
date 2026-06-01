// P1.14 — Tests for LegalConsentMatrix + LegalConsentManifestReceipt
// + lint that the operator runbook stays aligned with the matrix.
// Reason-trace Ns: cinema.prelaunch.legal.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Legal;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.LegalConsent;

[Trait("Phase", "Prelaunch-P1.14-LegalConsent")]
public sealed class LegalConsentMatrixTests
{
    public const string Ns = "cinema.prelaunch.legal";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Matrix ─────────────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 6 clearance rows pinned")]
    public void Has_6_Rows()
    {
        LegalConsentMatrix.Rows.Length.Should().Be(6);
        LegalConsentMatrix.CanonicalCategoryNames.Length.Should().Be(6);
    }

    [Fact(DisplayName = Ns + " | every locked category is in the matrix")]
    public void Categories_All_Present()
    {
        var expected = new[]
        {
            "AssetLibraryCc0", "LoraWeights", "MotifAudio",
            "MythologySourceText", "ReferenceFaces", "TtsVoiceSamples",
        };
        LegalConsentMatrix.CanonicalCategoryNames
            .Should().Equal(expected.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact(DisplayName = Ns + " | ReferenceFaces pins likeness consent + Bharat-Talent-Release-v1")]
    public void ReferenceFaces_Pin()
    {
        var row = LegalConsentMatrix.For("ReferenceFaces");
        row.ClearanceType.Should().Be(LegalConsentMatrix.ClearanceLikenessConsent);
        row.LicenseTag   .Should().Be("Bharat-Talent-Release-v1");
        row.CarryOverFromPhase.Should().Be("P1.13");
    }

    [Fact(DisplayName = Ns + " | LoraWeights pins CreativeML-OpenRAIL-M")]
    public void Lora_Pin()
    {
        var row = LegalConsentMatrix.For("LoraWeights");
        row.LicenseTag.Should().Be("CreativeML-OpenRAIL-M");
        row.ClearanceType.Should().Be(LegalConsentMatrix.ClearanceModelLicense);
    }

    [Fact(DisplayName = Ns + " | MotifAudio pins WorkForHire + Bharat-Internal-Owned")]
    public void Motif_Pin()
    {
        var row = LegalConsentMatrix.For("MotifAudio");
        row.ClearanceType.Should().Be(LegalConsentMatrix.ClearanceWorkForHire);
        row.LicenseTag   .Should().Be("Bharat-Internal-Owned");
        row.CarryOverFromPhase.Should().Be("P1.10");
    }

    [Fact(DisplayName = Ns + " | TtsVoiceSamples pins Sarvam + AI4Bharat provider ToS")]
    public void Tts_Pin()
    {
        var row = LegalConsentMatrix.For("TtsVoiceSamples");
        row.ClearanceType.Should().Be(LegalConsentMatrix.ClearanceProviderToS);
        row.LicenseTag   .Should().Contain("Sarvam");
        row.LicenseTag   .Should().Contain("AI4Bharat");
        row.CarryOverFromPhase.Should().Be("P1.11");
    }

    [Fact(DisplayName = Ns + " | AssetLibraryCc0 pins CC0-1.0 covering 4 known sources")]
    public void Cc0_Pin()
    {
        var row = LegalConsentMatrix.For("AssetLibraryCc0");
        row.LicenseTag.Should().Be("CC0-1.0");
        row.Source.Should().Contain("kenney");
        row.Source.Should().Contain("polyhaven");
        row.Source.Should().Contain("opengameart");
        row.Source.Should().Contain("mozilla_cv_indic");
    }

    [Fact(DisplayName = Ns + " | MythologySourceText pinned as public domain")]
    public void Mythology_Pin()
    {
        var row = LegalConsentMatrix.For("MythologySourceText");
        row.ClearanceType.Should().Be(LegalConsentMatrix.ClearancePublicDomain);
        row.LicenseTag   .Should().Be("Public-Domain");
        // N18 Phase U Wave U.1 (2026-05-30): the row's Source field
        // was generalised from a pilot-specific text (`"Mahabharata
        // (Vyasa, public domain text)"`) to a registry-driven universal
        // descriptor. The contract is now: the row pins the clearance
        // type + license tag; the specific story source is resolved
        // per-job via IStoryRegistry. Assert on the universal contract.
        row.Source       .Should().Contain("public-domain");
        row.Source       .Should().Contain("IStoryRegistry");
    }

    [Fact(DisplayName = Ns + " | carry-over phases cover P1.10, P1.11, P1.13 and pre-P1")]
    public void CarryOver_Coverage()
    {
        var phases = LegalConsentMatrix.CarryOverPhases;
        phases.Should().Contain("P1.10");
        phases.Should().Contain("P1.11");
        phases.Should().Contain("P1.13");
        phases.Should().Contain("Pre-P1 (E6.A4b)");
    }

    [Fact(DisplayName = Ns + " | unknown category throws Ns-prefixed KeyNotFound")]
    public void Unknown_Category_Throws()
    {
        Action act = () => LegalConsentMatrix.For("DoesNotExist");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | CanonicalCategoryNames is sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = LegalConsentMatrix.CanonicalCategoryNames
                       .OrderBy(n => n, StringComparer.Ordinal).ToArray();
        LegalConsentMatrix.CanonicalCategoryNames.Should().Equal(sorted);
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static LegalConsentManifestReceipt DraftReceipt()
        => new(
            Schema:             LegalConsentManifestReceipt.SchemaTag,
            RowCount:           LegalConsentMatrix.Rows.Length,
            Rows:               LegalConsentMatrix.Rows
                                  .Select(r => new LegalClearanceEntry(
                                      r.AssetCategory, r.ClearanceType,
                                      r.LicenseTag, r.Source, r.CarryOverFromPhase))
                                  .ToArray(),
            PublishedAtUtcIso:  "2026-05-14T00:00:00Z",
            OperatorId:         "ops-charter",
            ContentHashBlake2b: "",
            SignatureHex:       "");

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.legal.consent.manifest.v1)")]
    public void Schema_Pinned()
        => LegalConsentManifestReceipt.SchemaTag
              .Should().Be("cinema.legal.consent.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.prelaunch.legal)")]
    public void Signer_Ns_Pinned()
        => LegalConsentManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = LegalConsentManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        LegalConsentManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered RowCount fails verify")]
    public void Tampered_Count_Fails_Verify()
    {
        var signed   = LegalConsentManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var tampered = signed with { RowCount = 99 };
        LegalConsentManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | reordered rows still verify (Ordinal sort canonical)")]
    public void Reordered_Rows_Verifies()
    {
        var signed    = LegalConsentManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var reordered = signed with { Rows = signed.Rows.Reverse().ToArray() };
        var resigned  = LegalConsentManifestReceiptSigner.Sign(reordered, D, E, N);
        resigned.ContentHashBlake2b.Should().Be(signed.ContentHashBlake2b);
        resigned.SignatureHex      .Should().Be(signed.SignatureHex);
    }

    [Fact(DisplayName = Ns + " | tampered LicenseTag fails verify")]
    public void Tampered_Value_Fails_Verify()
    {
        var signed = LegalConsentManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var bad    = signed.Rows.Select(r =>
            r.AssetCategory == "ReferenceFaces"
                ? r with { LicenseTag = "Fake-License" }
                : r).ToArray();
        var tampered = signed with { Rows = bad };
        LegalConsentManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => LegalConsentManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails_Verify()
        => LegalConsentManifestReceiptSigner.Verify(DraftReceipt(), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => LegalConsentManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = LegalConsentManifestReceiptSigner.CanonicalJson(DraftReceipt());
        var b = LegalConsentManifestReceiptSigner.CanonicalJson(DraftReceipt());
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | LEGAL_CONSENT_RUNBOOK.md exists + covers every category")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "LEGAL_CONSENT_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.legal.consent.manifest.v1");
        text.Should().Contain("Honest Deferrals");
        foreach (var name in LegalConsentMatrix.CanonicalCategoryNames)
        {
            text.Should().Contain(name, Ns + "|runbook-missing-category-" + name);
        }
    }

    [Fact(DisplayName = Ns + " | runbook documents every carry-over phase")]
    public void Runbook_Covers_CarryOver_Phases()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "LEGAL_CONSENT_RUNBOOK.md");
        var text = File.ReadAllText(path);
        foreach (var phase in LegalConsentMatrix.CarryOverPhases)
        {
            text.Should().Contain(phase,
                Ns + "|runbook-missing-phase-" + phase);
        }
    }

    [Fact(DisplayName = Ns + " | runbook ships verbatim phase trigger")]
    public void Runbook_Has_Trigger()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "LEGAL_CONSENT_RUNBOOK.md");
        var text = File.ReadAllText(path);
        text.Should().Contain("brother lock p1.14 legal done");
    }

    [Fact(DisplayName = Ns + " | AssetLicenseAllowlist.cs CC0 canon aligns with matrix")]
    public void AssetLicenseAllowlist_Cs_Aligned()
    {
        var path = Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Assets", "V2",
            "Ingest", "AssetLicenseAllowlist.cs");
        File.Exists(path).Should().BeTrue(Ns + "|allowlist-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain("CC0-1.0");
        text.Should().Contain("kenney");
        text.Should().Contain("polyhaven");
        text.Should().Contain("opengameart");
        text.Should().Contain("mozilla_cv_indic");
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
