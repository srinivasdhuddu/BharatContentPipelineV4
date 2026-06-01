// P2.3 — Tests for StoryboardShotMatrix + StoryboardManifestReceipt +
// lint that the matrix aligns with P2.2 StoryPromptTemplateMatrix
// + with the runbook. Reason-trace Ns: cinema.phase2.storyboard.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Narrative.Prompts;
using SharedLibrary.Receipts;
using SharedLibrary.Storyboard;
using Xunit;

namespace IntegrationTests.Storyboard;

[Trait("Phase", "Phase2-P2.3-Storyboard")]
public sealed class StoryboardShotMatrixTests
{
    public const string Ns = "cinema.phase2.storyboard";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Matrix shape ───────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 13 story rows pinned (T01..T13)")]
    public void Has_13_Rows()
    {
        StoryboardShotMatrix.Rows.Length.Should().Be(13);
        StoryboardShotMatrix.CanonicalStoryIds.Length.Should().Be(13);
    }

    [Fact(DisplayName = Ns + " | exactly 3 canonical tiers (A,B,C)")]
    public void Has_3_Tiers()
    {
        var tiers = StoryboardShotMatrix.Rows
            .Select(r => r.Tier).Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, StringComparer.Ordinal).ToArray();
        tiers.Should().Equal(
            StoryboardShotMatrix.TierA,
            StoryboardShotMatrix.TierB,
            StoryboardShotMatrix.TierC);
    }

    [Fact(DisplayName = Ns + " | canonical camera vocabulary is 5 entries sorted Ordinal")]
    public void Canonical_Camera_Vocab()
    {
        StoryboardShotMatrix.CanonicalCameraMoves.Should().Equal(
            "close-up", "establishing", "medium", "over-shoulder", "wide");
    }

    [Fact(DisplayName = Ns + " | canonical actor vocabulary sorted Ordinal")]
    public void Canonical_Actor_Vocab()
    {
        StoryboardShotMatrix.CanonicalActors.Should().Equal(
            "arjuna", "child", "guest", "host", "krishna", "narrator");
    }

    [Theory(DisplayName = Ns + " | per-story (tier, beats, shots, cast, cycleLen) pinned")]
    [InlineData("T01", "A", 5,  5,  "narrator")]
    [InlineData("T02", "A", 5,  5,  "narrator")]
    [InlineData("T03", "A", 5,  5,  "narrator")]
    [InlineData("T04", "B", 8,  8,  "narrator")]
    [InlineData("T05", "B", 10, 10, "guest,host")]
    [InlineData("T06", "B", 8,  8,  "narrator")]
    [InlineData("T07", "C", 5,  5,  "arjuna,krishna,narrator")]
    [InlineData("T08", "C", 5,  5,  "child,narrator")]
    [InlineData("T09", "C", 5,  5,  "narrator")]
    [InlineData("T10", "C", 5,  5,  "narrator")]
    [InlineData("T11", "C", 5,  5,  "narrator")]
    [InlineData("T12", "C", 5,  5,  "narrator")]
    [InlineData("T13", "C", 5,  5,  "child,narrator")]
    public void Per_Story_Contract(string storyId, string tier, int beats, int shots, string castCsv)
    {
        var row = StoryboardShotMatrix.For(storyId);
        row.Tier      .Should().Be(tier);
        row.BeatCount .Should().Be(beats);
        row.ShotCount .Should().Be(shots);
        string.Join(",", row.ActorCast).Should().Be(castCsv);
        row.CameraCycle.Length.Should().Be(shots);
    }

    [Fact(DisplayName = Ns + " | CanonicalStoryIds sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = StoryboardShotMatrix.CanonicalStoryIds
                       .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        StoryboardShotMatrix.CanonicalStoryIds.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | unknown StoryId throws Ns-prefixed KeyNotFound")]
    public void Unknown_Story_Throws()
    {
        Action act = () => StoryboardShotMatrix.For("T99");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | every row: ShotCount == CameraCycle.Length, ActorCast sorted Ordinal, every cam in canon")]
    public void Rows_Well_Formed()
    {
        foreach (var r in StoryboardShotMatrix.Rows)
        {
            r.ShotCount.Should().Be(r.CameraCycle.Length, Ns + "|cycle-len-" + r.StoryId);
            r.ShotCount.Should().Be(r.BeatCount,          Ns + "|shot-eq-beat-" + r.StoryId);
            r.ActorCast.Should().NotBeEmpty(             Ns + "|cast-empty-" + r.StoryId);
            r.ActorCast.Should().BeInAscendingOrder(StringComparer.Ordinal,
                                                          Ns + "|cast-sort-"  + r.StoryId);
            foreach (var c in r.CameraCycle)
                StoryboardShotMatrix.CanonicalCameraMoves.Should().Contain(c,
                    Ns + "|unknown-cam-" + r.StoryId + "-" + c);
        }
    }

    // ───────────────────────── Cross-matrix alignment ─────────────────────

    [Theory(DisplayName = Ns + " | T01..T13 (Tier, BeatCount) matches P2.2 StoryPromptTemplateMatrix")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void P2_2_Alignment(string storyId)
    {
        var board  = StoryboardShotMatrix.For(storyId);
        var script = StoryPromptTemplateMatrix.For(storyId);
        board.Tier     .Should().Be(script.Tier);
        board.BeatCount.Should().Be(script.BeatCount);
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static StoryboardManifestReceipt DraftReceipt(string storyId)
    {
        var row    = StoryboardShotMatrix.For(storyId);
        var castCsv = string.Join(",", row.ActorCast);
        var camCsv  = string.Join(",", row.CameraCycle);
        var graph   = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes(storyId + "|" + castCsv + "|" + camCsv), 32);
        return new StoryboardManifestReceipt(
            Schema:                        StoryboardManifestReceipt.SchemaTag,
            StoryId:                       row.StoryId,
            Tier:                          row.Tier,
            BeatCount:                     row.BeatCount,
            ShotCount:                     row.ShotCount,
            ActorCastCanonicalCsv:         castCsv,
            CameraCycleCanonicalCsv:       camCsv,
            ShotGraphCanonicalHashBlake2b: Convert.ToHexString(graph.Digest),
            GeneratedAtUtcIso:             "2026-05-14T00:00:00Z",
            OperatorId:                    "ops-charter",
            ContentHashBlake2b:            "",
            SignatureHex:                  "");
    }

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.storyboard.manifest.v1)")]
    public void Schema_Pinned()
        => StoryboardManifestReceipt.SchemaTag.Should().Be("cinema.storyboard.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.phase2.storyboard)")]
    public void Signer_Ns_Pinned()
        => StoryboardManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = StoryboardManifestReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        StoryboardManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered ShotCount fails verify")]
    public void Tampered_ShotCount_Fails()
    {
        var signed   = StoryboardManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { ShotCount = 99 };
        StoryboardManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered ActorCastCanonicalCsv fails verify")]
    public void Tampered_Cast_Fails()
    {
        var signed   = StoryboardManifestReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        var tampered = signed with { ActorCastCanonicalCsv = "narrator" };
        StoryboardManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered CameraCycleCanonicalCsv fails verify")]
    public void Tampered_Cam_Fails()
    {
        var signed   = StoryboardManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { CameraCycleCanonicalCsv = "wide,wide,wide,wide,wide" };
        StoryboardManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered ShotGraphCanonicalHashBlake2b fails verify")]
    public void Tampered_Graph_Fails()
    {
        var signed   = StoryboardManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { ShotGraphCanonicalHashBlake2b = "deadbeef" };
        StoryboardManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => StoryboardManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails()
        => StoryboardManifestReceiptSigner.Verify(DraftReceipt("T02"), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => StoryboardManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = StoryboardManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        var b = StoryboardManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | STORYBOARD_RUNBOOK.md exists + lists every story + actor + camera move + triggers")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "STORYBOARD_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.storyboard.manifest.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother lock p2.3 storyboard done");
        text.Should().Contain("brother lock phase 2 cinema first done");
        foreach (var row in StoryboardShotMatrix.Rows)
            text.Should().Contain(row.StoryId, Ns + "|runbook-missing-" + row.StoryId);
        foreach (var actor in StoryboardShotMatrix.CanonicalActors)
            text.Should().Contain(actor, Ns + "|runbook-missing-actor-" + actor);
        foreach (var cam in StoryboardShotMatrix.CanonicalCameraMoves)
            text.Should().Contain(cam, Ns + "|runbook-missing-cam-" + cam);
    }

    [Fact(DisplayName = Ns + " | runbook defers motif (P2.5), rig (P2.6), render (P2.7), multi-nativity (Phase 5)")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "STORYBOARD_RUNBOOK.md"));
        text.Should().Contain("P2.5");
        text.Should().Contain("P2.6");
        text.Should().Contain("P2.7");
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
