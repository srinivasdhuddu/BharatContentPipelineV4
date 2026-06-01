// P2.1 — Tests for TierRenderBudgetMatrix + TierRenderBudget
// AttestationReceipt + lint that the per-story budgets in the
// matrix match the FiveTier xUnit literals + that the runbook
// covers every row. Reason-trace Ns: cinema.phase2.render-budget.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Receipts;
using SharedLibrary.RenderBudget;
using Xunit;

namespace IntegrationTests.RenderBudget;

[Trait("Phase", "Phase2-P2.1-RenderBudget")]
public sealed class TierRenderBudgetMatrixTests
{
    public const string Ns = "cinema.phase2.render-budget";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Matrix shape ───────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 9 story rows pinned (T01..T09)")]
    public void Has_9_Rows()
    {
        TierRenderBudgetMatrix.Rows.Length.Should().Be(9);
        TierRenderBudgetMatrix.CanonicalStoryIds.Length.Should().Be(9);
    }

    [Fact(DisplayName = Ns + " | exactly 3 canonical tiers (A,B,C)")]
    public void Has_3_Tiers()
    {
        TierRenderBudgetMatrix.CanonicalTiers.Should().Equal(
            TierRenderBudgetMatrix.TierA,
            TierRenderBudgetMatrix.TierB,
            TierRenderBudgetMatrix.TierC);
    }

    [Fact(DisplayName = Ns + " | T10..T13 explicitly pinned as deferred to P2.2")]
    public void Deferred_Stories_Pinned()
    {
        TierRenderBudgetMatrix.DeferredStoryIds.Should().Equal("T10", "T11", "T12", "T13");
    }

    [Theory(DisplayName = Ns + " | per-story (target, tolerance) matches FiveTier xUnit literal")]
    [InlineData("T01", "A", 30.0, 2.0)]
    [InlineData("T02", "A", 30.0, 2.0)]
    [InlineData("T03", "A", 30.0, 2.0)]
    [InlineData("T04", "B", 60.0, 3.0)]
    [InlineData("T05", "B", 90.0, 4.0)]
    [InlineData("T06", "B", 60.0, 3.0)]
    [InlineData("T07", "C", 30.0, 4.0)]
    [InlineData("T08", "C", 30.0, 4.0)]
    [InlineData("T09", "C", 30.0, 4.0)]
    public void Per_Story_Contract(string storyId, string tier, double target, double tol)
    {
        var row = TierRenderBudgetMatrix.For(storyId);
        row.Tier.Should().Be(tier);
        row.TargetDurationSec.Should().Be(target);
        row.ToleranceSec.Should().Be(tol);
    }

    [Fact(DisplayName = Ns + " | CanonicalStoryIds sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = TierRenderBudgetMatrix.CanonicalStoryIds
                       .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        TierRenderBudgetMatrix.CanonicalStoryIds.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | unknown StoryId throws Ns-prefixed KeyNotFound")]
    public void Unknown_Story_Throws()
    {
        Action act = () => TierRenderBudgetMatrix.For("T99");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | Honours() = true inside tolerance band, false outside")]
    public void Honours_Tolerance_Band()
    {
        var t02 = TierRenderBudgetMatrix.For("T02");
        TierRenderBudgetMatrix.Honours(t02, 30.0).Should().BeTrue();
        TierRenderBudgetMatrix.Honours(t02, 28.0).Should().BeTrue();   // boundary
        TierRenderBudgetMatrix.Honours(t02, 32.0).Should().BeTrue();   // boundary
        TierRenderBudgetMatrix.Honours(t02, 27.9).Should().BeFalse();
        TierRenderBudgetMatrix.Honours(t02, 32.1).Should().BeFalse();
        TierRenderBudgetMatrix.Honours(t02, 90.0).Should().BeFalse(); // the actual T02 failure
    }

    [Fact(DisplayName = Ns + " | every row has non-empty StoryId, Tier, positive Target+Tolerance")]
    public void Rows_Well_Formed()
    {
        foreach (var r in TierRenderBudgetMatrix.Rows)
        {
            r.StoryId.Should().NotBeNullOrWhiteSpace();
            r.Tier   .Should().NotBeNullOrWhiteSpace();
            r.TargetDurationSec.Should().BeGreaterThan(0);
            r.ToleranceSec     .Should().BeGreaterThan(0);
        }
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static TierRenderBudgetAttestationReceipt DraftReceipt(string storyId, double actualSec)
    {
        var row = TierRenderBudgetMatrix.For(storyId);
        return new TierRenderBudgetAttestationReceipt(
            Schema:             TierRenderBudgetAttestationReceipt.SchemaTag,
            StoryId:            row.StoryId,
            Tier:               row.Tier,
            TargetDurationSec:  row.TargetDurationSec,
            ToleranceSec:       row.ToleranceSec,
            ActualDurationSec:  actualSec,
            WithinBudget:       TierRenderBudgetMatrix.Honours(row, actualSec),
            PublishedAtUtcIso:  "2026-05-14T00:00:00Z",
            OperatorId:         "ops-charter",
            ContentHashBlake2b: "",
            SignatureHex:       "");
    }

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.render-budget.attestation.v1)")]
    public void Schema_Pinned()
        => TierRenderBudgetAttestationReceipt.SchemaTag
              .Should().Be("cinema.render-budget.attestation.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.phase2.render-budget)")]
    public void Signer_Ns_Pinned()
        => TierRenderBudgetAttestationReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = TierRenderBudgetAttestationReceiptSigner.Sign(
            DraftReceipt("T02", 30.0), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        TierRenderBudgetAttestationReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | signed WithinBudget=false receipt (T02 actual 90s) still verifies")]
    public void T02_Failure_Receipt_Verifies()
    {
        // The T02 baseline-44 failure as a signed truthful artefact.
        var signed = TierRenderBudgetAttestationReceiptSigner.Sign(
            DraftReceipt("T02", 90.021029), D, E, N);
        signed.WithinBudget.Should().BeFalse();
        TierRenderBudgetAttestationReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered ActualDurationSec fails verify")]
    public void Tampered_Actual_Fails_Verify()
    {
        var signed   = TierRenderBudgetAttestationReceiptSigner.Sign(
            DraftReceipt("T02", 30.0), D, E, N);
        var tampered = signed with { ActualDurationSec = 90.0 };
        TierRenderBudgetAttestationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered StoryId fails verify")]
    public void Tampered_Story_Fails_Verify()
    {
        var signed   = TierRenderBudgetAttestationReceiptSigner.Sign(
            DraftReceipt("T02", 30.0), D, E, N);
        var tampered = signed with { StoryId = "T07" };
        TierRenderBudgetAttestationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered WithinBudget bool fails verify")]
    public void Tampered_Verdict_Fails_Verify()
    {
        var signed   = TierRenderBudgetAttestationReceiptSigner.Sign(
            DraftReceipt("T02", 30.0), D, E, N);
        var tampered = signed with { WithinBudget = false };
        TierRenderBudgetAttestationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => TierRenderBudgetAttestationReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails_Verify()
        => TierRenderBudgetAttestationReceiptSigner.Verify(DraftReceipt("T02", 30.0), E, N)
              .Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => TierRenderBudgetAttestationReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = TierRenderBudgetAttestationReceiptSigner.CanonicalJson(DraftReceipt("T05", 90.0));
        var b = TierRenderBudgetAttestationReceiptSigner.CanonicalJson(DraftReceipt("T05", 90.0));
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    // P-CLEAN S4c: FiveTier T0X scaffold moved to DustForTheCinemaOS/FirstMovie/.
    // This cross-check resumes when TierRenderBudgetMatrix itself migrates to
    // the data-driven 9-dial taxonomy in S8 (director/render-budget extraction).
    [Fact(DisplayName = Ns + " | every FiveTier T0X test pins the same (target, tolerance) as the matrix",
          Skip = "P-CLEAN S4c: FiveTier xUnit fixtures in Dust; revisit in S8 director/budget extraction")]
    public void FiveTier_Tests_Aligned_With_Matrix()
    {
        var fiveTierDir = Path.Combine(RepoRoot(), "tests", "IntegrationTests", "FiveTier");
        Directory.Exists(fiveTierDir).Should().BeTrue(Ns + "|fivetier-dir-missing");

        foreach (var row in TierRenderBudgetMatrix.Rows)
        {
            // Locate the test file (T01_News_Reel_Test.cs etc.)
            var candidates = Directory.EnumerateFiles(fiveTierDir, row.StoryId + "_*_Test.cs",
                                                       SearchOption.TopDirectoryOnly).ToArray();
            candidates.Should().NotBeEmpty(Ns + "|fivetier-missing-" + row.StoryId);

            var text = File.ReadAllText(candidates[0]);
            text.Should().Contain($"TargetDurationSec = {row.TargetDurationSec:F1}",
                Ns + "|target-drift-" + row.StoryId);
            // Tolerance may be followed by ')' or ',' (with because-clause).
            text.Should().Contain($"BeApproximately(TargetDurationSec, {row.ToleranceSec:F1}",
                Ns + "|tolerance-drift-" + row.StoryId);
        }
    }

    [Fact(DisplayName = Ns + " | PROD_RENDER_BUDGET_RUNBOOK.md exists + lists every story + records honest deferrals")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "PROD_RENDER_BUDGET_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.render-budget.attestation.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother lock p2.1 render budget pinned");
        text.Should().Contain("brother lock phase 2 cinema first done");
        foreach (var row in TierRenderBudgetMatrix.Rows)
        {
            text.Should().Contain(row.StoryId, Ns + "|runbook-missing-" + row.StoryId);
        }
        foreach (var deferred in TierRenderBudgetMatrix.DeferredStoryIds)
        {
            text.Should().Contain(deferred, Ns + "|runbook-missing-deferred-" + deferred);
        }
    }

    [Fact(DisplayName = Ns + " | runbook explicitly defers T02 baseline-44 failure to P2.4 / P2.7")]
    public void Runbook_Defers_T02_Failure()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "PROD_RENDER_BUDGET_RUNBOOK.md");
        var text = File.ReadAllText(path);
        text.Should().Contain("P2.4");
        text.Should().Contain("P2.7");
        text.Should().Contain("baseline-44");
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
