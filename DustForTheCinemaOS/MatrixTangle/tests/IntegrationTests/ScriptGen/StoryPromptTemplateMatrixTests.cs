// P2.2 — Tests for StoryPromptTemplateMatrix +
// ScriptManifestReceipt + lint that the matrix budgets align with
// P2.1 TierRenderBudgetMatrix (T01..T09) + with FiveTier xUnit
// BeatCount literals + with the runbook. Reason-trace Ns:
// cinema.phase2.script-gen.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Narrative.Prompts;
using SharedLibrary.Receipts;
using SharedLibrary.RenderBudget;
using Xunit;

namespace IntegrationTests.ScriptGen;

[Trait("Phase", "Phase2-P2.2-ScriptGen")]
public sealed class StoryPromptTemplateMatrixTests
{
    public const string Ns = "cinema.phase2.script-gen";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Matrix shape ───────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 13 story rows pinned (T01..T13)")]
    public void Has_13_Rows()
    {
        StoryPromptTemplateMatrix.Rows.Length.Should().Be(13);
        StoryPromptTemplateMatrix.CanonicalStoryIds.Length.Should().Be(13);
    }

    [Fact(DisplayName = Ns + " | exactly 3 canonical tiers (A,B,C)")]
    public void Has_3_Tiers()
    {
        var tiers = StoryPromptTemplateMatrix.Rows
            .Select(r => r.Tier).Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, StringComparer.Ordinal).ToArray();
        tiers.Should().Equal(
            StoryPromptTemplateMatrix.TierA,
            StoryPromptTemplateMatrix.TierB,
            StoryPromptTemplateMatrix.TierC);
    }

    [Fact(DisplayName = Ns + " | T10..T13 are pinned as NewlyPinnedStoryIds")]
    public void Newly_Pinned_Set()
    {
        StoryPromptTemplateMatrix.NewlyPinnedStoryIds
            .Should().Equal("T10", "T11", "T12", "T13");
    }

    [Theory(DisplayName = Ns + " | per-story (tier, genre, target, tol, beats) pinned")]
    [InlineData("T01", "A", "news",         30.0, 2.0, 5)]
    [InlineData("T02", "A", "devotional",   30.0, 2.0, 5)]
    [InlineData("T03", "A", "motivational", 30.0, 2.0, 5)]
    [InlineData("T04", "B", "storytelling", 60.0, 3.0, 8)]
    [InlineData("T05", "B", "podcast",      90.0, 4.0, 10)]
    [InlineData("T06", "B", "history",      60.0, 3.0, 8)]
    [InlineData("T07", "C", "mythology",    30.0, 4.0, 5)]
    [InlineData("T08", "C", "kids",         30.0, 4.0, 5)]
    [InlineData("T09", "C", "explainer",    30.0, 4.0, 5)]
    [InlineData("T10", "C", "reflection",   30.0, 4.0, 5)]
    [InlineData("T11", "C", "festival",     30.0, 4.0, 5)]
    [InlineData("T12", "C", "folk",         30.0, 4.0, 5)]
    [InlineData("T13", "C", "children",     30.0, 4.0, 5)]
    public void Per_Story_Contract(string storyId, string tier, string genre,
                                   double target, double tol, int beats)
    {
        var row = StoryPromptTemplateMatrix.For(storyId);
        row.Tier             .Should().Be(tier);
        row.Genre            .Should().Be(genre);
        row.TargetDurationSec.Should().Be(target);
        row.ToleranceSec     .Should().Be(tol);
        row.BeatCount        .Should().Be(beats);
        row.PromptTemplate   .Should().Contain("story=" + storyId);
        row.PromptTemplate   .Should().Contain("genre=" + genre);
        row.PromptTemplate   .Should().Contain("beats=" + beats);
    }

    [Fact(DisplayName = Ns + " | CanonicalStoryIds sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = StoryPromptTemplateMatrix.CanonicalStoryIds
                       .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        StoryPromptTemplateMatrix.CanonicalStoryIds.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | CanonicalGenres are 13 distinct, sorted Ordinal")]
    public void Canonical_Genres()
    {
        StoryPromptTemplateMatrix.CanonicalGenres.Length.Should().Be(13);
        var sorted = StoryPromptTemplateMatrix.CanonicalGenres
                       .OrderBy(g => g, StringComparer.Ordinal).ToArray();
        StoryPromptTemplateMatrix.CanonicalGenres.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | unknown StoryId throws Ns-prefixed KeyNotFound")]
    public void Unknown_Story_Throws()
    {
        Action act = () => StoryPromptTemplateMatrix.For("T99");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | RenderPrompt slot-fills topic deterministically")]
    public void RenderPrompt_SlotFills()
    {
        var p1 = StoryPromptTemplateMatrix.RenderPrompt("T02",
            "A devotional vignette: Lord Krishna playing his flute.");
        var p2 = StoryPromptTemplateMatrix.RenderPrompt("T02",
            "A devotional vignette: Lord Krishna playing his flute.");
        p1.Should().Be(p2); // deterministic
        p1.Should().Contain("Topic: A devotional vignette");
        p1.Should().NotContain("{topic}");
        p1.Should().Contain("story=T02");
        p1.Should().Contain("genre=devotional");
        p1.Should().Contain("beats=5");
        p1.Should().Contain("target=30.0s");
    }

    [Fact(DisplayName = Ns + " | RenderPrompt with null topic throws")]
    public void RenderPrompt_Null_Throws()
    {
        Action act = () => StoryPromptTemplateMatrix.RenderPrompt("T02", null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | every row has non-empty StoryId, Tier, Genre, positive Target+Tol+Beats")]
    public void Rows_Well_Formed()
    {
        foreach (var r in StoryPromptTemplateMatrix.Rows)
        {
            r.StoryId          .Should().NotBeNullOrWhiteSpace();
            r.Tier             .Should().NotBeNullOrWhiteSpace();
            r.Genre            .Should().NotBeNullOrWhiteSpace();
            r.TargetDurationSec.Should().BeGreaterThan(0);
            r.ToleranceSec     .Should().BeGreaterThan(0);
            r.BeatCount        .Should().BeGreaterThan(0);
            r.PromptTemplate   .Should().NotBeNullOrWhiteSpace();
        }
    }

    // ───────────────────────── Cross-matrix alignment ─────────────────────

    [Theory(DisplayName = Ns + " | T01..T09 matches P2.1 TierRenderBudgetMatrix (Tier, Target, Tol)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    public void P2_1_Alignment(string storyId)
    {
        var script = StoryPromptTemplateMatrix.For(storyId);
        var budget = TierRenderBudgetMatrix.For(storyId);
        script.Tier             .Should().Be(budget.Tier);
        script.TargetDurationSec.Should().Be(budget.TargetDurationSec);
        script.ToleranceSec     .Should().Be(budget.ToleranceSec);
    }

    [Fact(DisplayName = Ns + " | NewlyPinnedStoryIds equals P2.1 DeferredStoryIds")]
    public void Newly_Pinned_Closes_Deferred()
    {
        StoryPromptTemplateMatrix.NewlyPinnedStoryIds
            .Should().Equal(TierRenderBudgetMatrix.DeferredStoryIds);
    }

    // P-CLEAN S4c: FiveTier T0X scaffold moved to DustForTheCinemaOS/FirstMovie/.
    // This cross-check resumes when StoryPromptTemplateMatrix itself migrates to
    // the data-driven 9-dial taxonomy in S7 (matrix tangle extraction).
    [Theory(DisplayName = Ns + " | T01..T09 BeatCount matches FiveTier xUnit literal",
            Skip = "P-CLEAN S4c: FiveTier xUnit fixtures in Dust; revisit in S7 matrix extraction")]
    [InlineData("T01", 5)][InlineData("T02", 5)][InlineData("T03", 5)]
    [InlineData("T04", 8)][InlineData("T05", 10)][InlineData("T06", 8)]
    [InlineData("T07", 5)][InlineData("T08", 5)][InlineData("T09", 5)]
    public void BeatCount_Aligned_With_FiveTier(string storyId, int expectedBeats)
    {
        StoryPromptTemplateMatrix.For(storyId).BeatCount.Should().Be(expectedBeats);

        var fiveTierDir = Path.Combine(RepoRoot(), "tests", "IntegrationTests", "FiveTier");
        var candidates  = Directory.EnumerateFiles(fiveTierDir, storyId + "_*_Test.cs",
                                                    SearchOption.TopDirectoryOnly)
                                    .Where(p => !Path.GetFileName(p).Contains("Placeholder"))
                                    .ToArray();
        candidates.Should().NotBeEmpty(Ns + "|fivetier-missing-" + storyId);
        var text  = File.ReadAllText(candidates[0]);
        var match = Regex.Match(text, @"BeatCount\s*=\s*(\d+)");
        match.Success.Should().BeTrue(Ns + "|beatcount-not-found-" + storyId);
        int.Parse(match.Groups[1].Value).Should().Be(expectedBeats,
            Ns + "|beatcount-drift-" + storyId);
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static ScriptManifestReceipt DraftReceipt(string storyId)
    {
        var row = StoryPromptTemplateMatrix.For(storyId);
        var templateHash = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(row.PromptTemplate), 32);
        var scriptHash   = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes("fixture-script-" + storyId), 32);
        return new ScriptManifestReceipt(
            Schema:                     ScriptManifestReceipt.SchemaTag,
            StoryId:                    row.StoryId,
            Tier:                       row.Tier,
            Genre:                      row.Genre,
            TargetDurationSec:          row.TargetDurationSec,
            ToleranceSec:               row.ToleranceSec,
            BeatCount:                  row.BeatCount,
            PromptTemplateHashBlake2b:  Convert.ToHexString(templateHash.Digest),
            ScriptCanonicalHashBlake2b: Convert.ToHexString(scriptHash.Digest),
            GeneratedAtUtcIso:          "2026-05-14T00:00:00Z",
            OperatorId:                 "ops-charter",
            ContentHashBlake2b:         "",
            SignatureHex:               "");
    }

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.script.manifest.v1)")]
    public void Schema_Pinned()
        => ScriptManifestReceipt.SchemaTag.Should().Be("cinema.script.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.phase2.script-gen)")]
    public void Signer_Ns_Pinned()
        => ScriptManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = ScriptManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        ScriptManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered StoryId fails verify")]
    public void Tampered_Story_Fails_Verify()
    {
        var signed   = ScriptManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { StoryId = "T07" };
        ScriptManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered BeatCount fails verify")]
    public void Tampered_BeatCount_Fails_Verify()
    {
        var signed   = ScriptManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { BeatCount = 99 };
        ScriptManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered ScriptCanonicalHashBlake2b fails verify")]
    public void Tampered_ScriptHash_Fails_Verify()
    {
        var signed   = ScriptManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { ScriptCanonicalHashBlake2b = "deadbeef" };
        ScriptManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => ScriptManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails_Verify()
        => ScriptManifestReceiptSigner.Verify(DraftReceipt("T02"), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => ScriptManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = ScriptManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        var b = ScriptManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | SCRIPT_GEN_RUNBOOK.md exists + lists every story + genre + triggers")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "SCRIPT_GEN_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.script.manifest.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother lock p2.2 script gen done");
        text.Should().Contain("brother lock phase 2 cinema first done");
        foreach (var row in StoryPromptTemplateMatrix.Rows)
        {
            text.Should().Contain(row.StoryId, Ns + "|runbook-missing-" + row.StoryId);
            text.Should().Contain(row.Genre,   Ns + "|runbook-missing-genre-" + row.Genre);
        }
    }

    [Fact(DisplayName = Ns + " | runbook defers LLM, storyboard, voice-trim, composer, multi-nativity")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "SCRIPT_GEN_RUNBOOK.md"));
        text.Should().Contain("P2.3");
        text.Should().Contain("P2.4");
        text.Should().Contain("P2.8");
        text.Should().Contain("P2.11");
        text.Should().Contain("Phase 5");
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
