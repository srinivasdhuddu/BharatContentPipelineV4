// P2.9 — Tests for LegalPublishGateMatrix +
// LegalPublishGateManifestReceipt. Reason-trace Ns:
// cinema.phase2.legal-gate. Vow-11 charter eligible.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Legal;
using SharedLibrary.LegalGate;
using SharedLibrary.Receipts;
using SharedLibrary.RenderDispatch;
using SharedLibrary.StoryBundle;
using Xunit;

namespace IntegrationTests.LegalGate;

[Trait("Phase", "Phase2-P2.9-LegalGate")]
public sealed class LegalPublishGateMatrixTests
{
    public const string Ns = "cinema.phase2.legal-gate";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Constants / shape ──────────────────────────

    [Fact(DisplayName = Ns + " | Ns constant pinned")]
    public void Ns_Pinned() => LegalPublishGateMatrix.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | DecisionPass = 'PASS'")]
    public void Pass_Pinned() => LegalPublishGateMatrix.DecisionPass.Should().Be("PASS");

    [Fact(DisplayName = Ns + " | DecisionBlock = 'BLOCK'")]
    public void Block_Pinned() => LegalPublishGateMatrix.DecisionBlock.Should().Be("BLOCK");

    [Fact(DisplayName = Ns + " | CanonicalStoryIds mirrors P2.7/P2.8 (13)")]
    public void StoryIds_Mirror()
    {
        LegalPublishGateMatrix.CanonicalStoryIds.Length.Should().Be(13);
        LegalPublishGateMatrix.CanonicalStoryIds.Should().Equal(
            BlenderShotDispatchMatrix.CanonicalStoryIds);
    }

    [Fact(DisplayName = Ns + " | RequiredAssetCategories = full P1.14 set (6)")]
    public void Required_Cats_FullSet()
        => LegalPublishGateMatrix.RequiredAssetCategoriesAllStories
            .Should().Equal(LegalConsentMatrix.CanonicalCategoryNames);

    [Fact(DisplayName = Ns + " | PlanAll returns 13 plans")]
    public void PlanAll_13()
        => LegalPublishGateMatrix.PlanAll().Length.Should().Be(13);

    [Fact(DisplayName = Ns + " | Plan(null) throws")]
    public void Null_Throws()
    {
        Action act = () => LegalPublishGateMatrix.Plan(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | unknown StoryId propagates KeyNotFound")]
    public void Unknown_Throws()
    {
        Action act = () => LegalPublishGateMatrix.Plan("T99");
        act.Should().Throw<KeyNotFoundException>();
    }

    // ───────────────────────── Per-story PASS surface ──────────────────────

    [Theory(DisplayName = Ns + " | every story PASSes (full P1.14 set present)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Decision_Is_Pass(string storyId)
    {
        var p = LegalPublishGateMatrix.Plan(storyId);
        p.GateDecision.Should().Be("PASS");
        p.PublishAllowed.Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | PlanAll: 13 PASS / 0 BLOCK")]
    public void PlanAll_All_Pass()
    {
        var plans = LegalPublishGateMatrix.PlanAll();
        plans.Count(p => p.GateDecision == "PASS").Should().Be(13);
        plans.Count(p => p.GateDecision == "BLOCK").Should().Be(0);
    }

    [Theory(DisplayName = Ns + " | Tier mirrors P2.8 bundle Tier")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Tier_Mirrors_P2_8(string storyId)
        => LegalPublishGateMatrix.Plan(storyId).Tier
            .Should().Be(StoryOutputBundleMatrix.Plan(storyId).Tier);

    [Theory(DisplayName = Ns + " | RequiredAssetCategories = full P1.14 set per story")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Required_Cats_Per_Story(string storyId)
        => LegalPublishGateMatrix.Plan(storyId).RequiredAssetCategories
            .Should().Equal(LegalConsentMatrix.CanonicalCategoryNames);

    [Fact(DisplayName = Ns + " | Reason contains Ns + story + tier + decision + allowed + categories")]
    public void Reason_Surface()
    {
        var p = LegalPublishGateMatrix.Plan("T05");
        p.Reason.Should().Contain(Ns).And.Contain("T05")
                 .And.Contain("tier=B").And.Contain("decision=PASS")
                 .And.Contain("allowed=true").And.Contain("categories=6");
    }

    // ───────────────────────── Upstream-contract hashes ────────────────────

    [Theory(DisplayName = Ns + " | every hash is 16 uppercase hex chars")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Hashes_Shape(string storyId)
    {
        var p = LegalPublishGateMatrix.Plan(storyId);
        foreach (var h in new[] {
            p.BundleContractHashHex, p.LegalManifestHashHex,
            p.RequiredCategoriesHashHex })
        {
            h.Should().NotBeNullOrEmpty();
            h.Length.Should().Be(16);
            h.Should().MatchRegex("^[0-9A-F]{16}$");
        }
    }

    [Theory(DisplayName = Ns + " | hashes are deterministic across runs")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Hashes_Deterministic(string storyId)
    {
        var a = LegalPublishGateMatrix.Plan(storyId);
        var b = LegalPublishGateMatrix.Plan(storyId);
        a.BundleContractHashHex.Should().Be(b.BundleContractHashHex);
        a.LegalManifestHashHex.Should().Be(b.LegalManifestHashHex);
        a.RequiredCategoriesHashHex.Should().Be(b.RequiredCategoriesHashHex);
    }

    [Fact(DisplayName = Ns + " | LegalManifestHashHex is identical across all 13 stories (global P1.14)")]
    public void Legal_Hash_Identical_Across_Stories()
    {
        var plans = LegalPublishGateMatrix.PlanAll();
        plans.Select(p => p.LegalManifestHashHex).Distinct().Count().Should().Be(1);
    }

    [Fact(DisplayName = Ns + " | BundleContractHashHex is distinct across all 13 stories")]
    public void Bundle_Hash_Distinct_Across_Stories()
    {
        var plans = LegalPublishGateMatrix.PlanAll();
        plans.Select(p => p.BundleContractHashHex).Distinct().Count().Should().Be(13);
    }

    [Fact(DisplayName = Ns + " | RequiredCategoriesHashHex is distinct across all 13 stories")]
    public void ReqCats_Hash_Distinct_Across_Stories()
    {
        var plans = LegalPublishGateMatrix.PlanAll();
        plans.Select(p => p.RequiredCategoriesHashHex).Distinct().Count().Should().Be(13);
    }

    // ───────────────────────── Tamper sensitivity ──────────────────────────

    [Fact(DisplayName = Ns + " | BundleContractContent: tamper on argv changes hash")]
    public void Tamper_Argv_Changes_Hash()
    {
        var p   = StoryOutputBundleMatrix.Plan("T01");
        var pT  = p with { FfmpegArgvCanonical = p.FfmpegArgvCanonical + "|tampered" };
        var h1  = LegalPublishGateMatrix.HashHex16(
                    LegalPublishGateMatrix.BundleContractContent(p));
        var h2  = LegalPublishGateMatrix.HashHex16(
                    LegalPublishGateMatrix.BundleContractContent(pT));
        h1.Should().NotBe(h2);
    }

    [Fact(DisplayName = Ns + " | BundleContractContent: tamper on dispatch hash changes hash")]
    public void Tamper_Dispatch_Changes_Hash()
    {
        var p   = StoryOutputBundleMatrix.Plan("T01");
        var pT  = p with { DispatchContractHashHex = "DEADBEEFDEADBEEF" };
        var h1  = LegalPublishGateMatrix.HashHex16(
                    LegalPublishGateMatrix.BundleContractContent(p));
        var h2  = LegalPublishGateMatrix.HashHex16(
                    LegalPublishGateMatrix.BundleContractContent(pT));
        h1.Should().NotBe(h2);
    }

    [Fact(DisplayName = Ns + " | LegalManifestContractContent contains P1.14 Ns + every category")]
    public void Legal_Content_Surface()
    {
        var s = LegalPublishGateMatrix.LegalManifestContractContent();
        s.Should().Contain(LegalConsentMatrix.Ns);
        foreach (var cat in LegalConsentMatrix.CanonicalCategoryNames)
            s.Should().Contain(cat);
    }

    [Fact(DisplayName = Ns + " | BundleContractContent(null) throws")]
    public void Bundle_Content_Null_Throws()
    {
        Action act = () => LegalPublishGateMatrix.BundleContractContent(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | RequiredCategoriesContent(null story) throws")]
    public void ReqCats_Null_Story_Throws()
    {
        Action act = () => LegalPublishGateMatrix.RequiredCategoriesContent(
            null!, LegalPublishGateMatrix.RequiredAssetCategoriesAllStories);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | HashHex16: 16 uppercase hex chars")]
    public void HashHex16_Shape()
    {
        var h = LegalPublishGateMatrix.HashHex16("hello");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | HashHex16 deterministic")]
    public void HashHex16_Deterministic()
        => LegalPublishGateMatrix.HashHex16("payload")
            .Should().Be(LegalPublishGateMatrix.HashHex16("payload"));

    [Fact(DisplayName = Ns + " | HashHex16 distinguishes inputs")]
    public void HashHex16_Different()
        => LegalPublishGateMatrix.HashHex16("a")
            .Should().NotBe(LegalPublishGateMatrix.HashHex16("b"));

    [Fact(DisplayName = Ns + " | HashHex16(null) throws")]
    public void HashHex16_Null_Throws()
    {
        Action act = () => LegalPublishGateMatrix.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Signed receipt ──────────────────────────────

    [Fact(DisplayName = Ns + " | signer Ns pinned")]
    public void Signer_Ns_Pinned()
        => LegalPublishGateManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | schema tag pinned to v1")]
    public void Schema_Tag_Pinned()
        => LegalPublishGateManifestReceipt.SchemaTag
            .Should().Be("cinema.legal-publish-gate.manifest.v1");

    [Theory(DisplayName = Ns + " | sign + verify round-trips for every story")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Sign_Verify_RoundTrip(string storyId)
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt(storyId), D, E, N);
        LegalPublishGateManifestReceiptSigner.Verify(s, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tamper on BundleContractHashHex fails verify")]
    public void Tamper_Bundle_Fails()
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { BundleContractHashHex = "DEADBEEFDEADBEEF" };
        LegalPublishGateManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on LegalManifestHashHex fails verify")]
    public void Tamper_Legal_Fails()
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { LegalManifestHashHex = "FEEDFACEFEEDFACE" };
        LegalPublishGateManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on RequiredCategoriesHashHex fails verify")]
    public void Tamper_ReqCats_Fails()
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { RequiredCategoriesHashHex = "0000000000000000" };
        LegalPublishGateManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on GateDecision (PASS→BLOCK) fails verify")]
    public void Tamper_Decision_Fails()
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { GateDecision = "BLOCK" };
        LegalPublishGateManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on PublishAllowed (true→false) fails verify")]
    public void Tamper_Allowed_Fails()
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { PublishAllowed = false };
        LegalPublishGateManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on RequiredCategoriesCsv fails verify")]
    public void Tamper_ReqCsv_Fails()
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { RequiredCategoriesCsv = "Hijack" };
        LegalPublishGateManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on StoryId fails verify")]
    public void Tamper_StoryId_Fails()
    {
        var s = LegalPublishGateManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { StoryId = "T99" };
        LegalPublishGateManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Verify(null) returns false")]
    public void Verify_Null_False()
        => LegalPublishGateManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Verify with empty sig returns false")]
    public void Verify_Empty_Sig_False()
    {
        var r = DraftReceipt("T01") with { ContentHashBlake2b = "abc", SignatureHex = "" };
        LegalPublishGateManifestReceiptSigner.Verify(r, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Sign(null) throws")]
    public void Sign_Null_Throws()
    {
        Action act = () => LegalPublishGateManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | CanonicalJson is deterministic")]
    public void Canonical_Json_Deterministic()
    {
        var r = DraftReceipt("T05");
        var a = LegalPublishGateManifestReceiptSigner.CanonicalJson(r);
        var b = LegalPublishGateManifestReceiptSigner.CanonicalJson(r);
        a.Should().Equal(b);
    }

    [Fact(DisplayName = Ns + " | CanonicalJson differs across stories")]
    public void Canonical_Json_Differs()
    {
        var a = LegalPublishGateManifestReceiptSigner.CanonicalJson(DraftReceipt("T01"));
        var b = LegalPublishGateManifestReceiptSigner.CanonicalJson(DraftReceipt("T13"));
        a.Should().NotEqual(b);
    }

    [Fact(DisplayName = Ns + " | HashHex16 helper returns 16 uppercase hex")]
    public void Signer_HashHex16_Shape()
    {
        var h = LegalPublishGateManifestReceiptSigner.HashHex16("argv");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | HashHex16 helper null throws")]
    public void Signer_HashHex16_Null_Throws()
    {
        Action act = () => LegalPublishGateManifestReceiptSigner.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Runbook lint ───────────────────────────────

    [Fact(DisplayName = Ns + " | LEGAL_PUBLISH_GATE_RUNBOOK.md exists + lints surface")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "LEGAL_PUBLISH_GATE_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing|" + path);
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.legal-publish-gate.manifest.v1");
        text.Should().Contain("P2.8");
        text.Should().Contain("P1.14");
        text.Should().Contain("PASS");
        text.Should().Contain("BLOCK");
        text.Should().Contain("brother proceed p2.9 legal gate live");
        text.Should().Contain("brother lock p2.9 legal gate live");
    }

    [Fact(DisplayName = Ns + " | runbook lists 8 honest deferrals (Vow-12)")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "LEGAL_PUBLISH_GATE_RUNBOOK.md"));
        text.Should().Contain("Vow-12");
        text.Should().Contain("Per-story category subsetting");
        text.Should().Contain("external legal-register");
        text.Should().Contain("PublishAllowed is advisory");
    }

    // ───────────────────────── Helpers ─────────────────────────────────────

    private static LegalPublishGateManifestReceipt DraftReceipt(string storyId)
    {
        var p = LegalPublishGateMatrix.Plan(storyId);
        return new LegalPublishGateManifestReceipt(
            Schema:                    LegalPublishGateManifestReceipt.SchemaTag,
            StoryId:                   p.StoryId,
            Tier:                      p.Tier,
            BundleContractHashHex:     p.BundleContractHashHex,
            LegalManifestHashHex:      p.LegalManifestHashHex,
            RequiredCategoriesCsv:     string.Join(",", p.RequiredAssetCategories),
            RequiredCategoriesHashHex: p.RequiredCategoriesHashHex,
            GateDecision:              p.GateDecision,
            PublishAllowed:            p.PublishAllowed,
            GeneratedAtUtcIso:         "2026-05-04T12:00:00Z",
            OperatorId:                "bcp-test",
            ContentHashBlake2b:        "",
            SignatureHex:              "");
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
