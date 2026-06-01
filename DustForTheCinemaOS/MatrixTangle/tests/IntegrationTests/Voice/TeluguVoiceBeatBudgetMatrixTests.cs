// P2.4 — Tests for TeluguVoiceBeatBudgetMatrix +
// VoiceTrackManifestReceipt + alignment with P2.1 (TierRenderBudget)
// and P2.2 (StoryPromptTemplate). Reason-trace Ns:
// cinema.phase2.telugu-voice.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Narrative.Prompts;
using SharedLibrary.Receipts;
using SharedLibrary.RenderBudget;
using SharedLibrary.Voice;
using Xunit;

namespace IntegrationTests.Voice;

[Trait("Phase", "Phase2-P2.4-TeluguVoice")]
public sealed class TeluguVoiceBeatBudgetMatrixTests
{
    public const string Ns = "cinema.phase2.telugu-voice";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Matrix shape ───────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 13 rows pinned (T01..T13)")]
    public void Has_13_Rows()
    {
        TeluguVoiceBeatBudgetMatrix.Rows.Length.Should().Be(13);
        TeluguVoiceBeatBudgetMatrix.CanonicalStoryIds.Length.Should().Be(13);
    }

    [Fact(DisplayName = Ns + " | language pinned (te = Telugu N1)")]
    public void Language_Pinned()
        => TeluguVoiceBeatBudgetMatrix.Language.Should().Be("te");

    [Fact(DisplayName = Ns + " | CanonicalStoryIds sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = TeluguVoiceBeatBudgetMatrix.CanonicalStoryIds
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        TeluguVoiceBeatBudgetMatrix.CanonicalStoryIds.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | unknown StoryId throws Ns-prefixed KeyNotFound")]
    public void Unknown_Throws()
    {
        Action act = () => TeluguVoiceBeatBudgetMatrix.For("T99");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Theory(DisplayName = Ns + " | per-story (tier, beats, total, perBeat, perBeatTol) pinned")]
    [InlineData("T01", "A", 5,  30.0, 2.0, 6.0,  0.4)]
    [InlineData("T02", "A", 5,  30.0, 2.0, 6.0,  0.4)]
    [InlineData("T03", "A", 5,  30.0, 2.0, 6.0,  0.4)]
    [InlineData("T04", "B", 8,  60.0, 3.0, 7.5,  0.375)]
    [InlineData("T05", "B", 10, 90.0, 4.0, 9.0,  0.4)]
    [InlineData("T06", "B", 8,  60.0, 3.0, 7.5,  0.375)]
    [InlineData("T07", "C", 5,  30.0, 4.0, 6.0,  0.8)]
    [InlineData("T08", "C", 5,  30.0, 4.0, 6.0,  0.8)]
    [InlineData("T09", "C", 5,  30.0, 4.0, 6.0,  0.8)]
    [InlineData("T10", "C", 5,  30.0, 4.0, 6.0,  0.8)]
    [InlineData("T11", "C", 5,  30.0, 4.0, 6.0,  0.8)]
    [InlineData("T12", "C", 5,  30.0, 4.0, 6.0,  0.8)]
    [InlineData("T13", "C", 5,  30.0, 4.0, 6.0,  0.8)]
    public void Per_Story_Contract(string id, string tier, int beats,
        double total, double totTol, double perBeat, double perBeatTol)
    {
        var r = TeluguVoiceBeatBudgetMatrix.For(id);
        r.Tier               .Should().Be(tier);
        r.BeatCount          .Should().Be(beats);
        r.TotalTargetSec     .Should().BeApproximately(total,      1e-9);
        r.TotalToleranceSec  .Should().BeApproximately(totTol,     1e-9);
        r.PerBeatTargetSec   .Should().BeApproximately(perBeat,    1e-9);
        r.PerBeatToleranceSec.Should().BeApproximately(perBeatTol, 1e-9);
    }

    // ───────────────────────── Cross-matrix alignment ─────────────────────

    [Theory(DisplayName = Ns + " | P2.1 budget alignment (total/tolerance)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    public void P2_1_Alignment(string id)
    {
        var voice  = TeluguVoiceBeatBudgetMatrix.For(id);
        var budget = TierRenderBudgetMatrix.For(id);
        voice.TotalTargetSec   .Should().BeApproximately(budget.TargetDurationSec, 1e-9);
        voice.TotalToleranceSec.Should().BeApproximately(budget.ToleranceSec,      1e-9);
    }

    [Theory(DisplayName = Ns + " | P2.2 beat-count alignment")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void P2_2_Alignment(string id)
    {
        var voice  = TeluguVoiceBeatBudgetMatrix.For(id);
        var script = StoryPromptTemplateMatrix.For(id);
        voice.BeatCount.Should().Be(script.BeatCount);
        voice.Tier     .Should().Be(script.Tier);
    }

    // ───────────────────────── HonoursBeat ────────────────────────────────

    [Fact(DisplayName = Ns + " | HonoursBeat true at exact target")]
    public void Honours_Exact()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, 6.0).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | HonoursBeat true at lower edge")]
    public void Honours_LowEdge()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, 5.6).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | HonoursBeat true at upper edge")]
    public void Honours_HighEdge()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, 6.4).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | HonoursBeat false beyond upper edge")]
    public void Honours_AboveBand()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, 18.0).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | HonoursBeat false below lower edge")]
    public void Honours_BelowBand()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, 4.0).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | HonoursBeat false for NaN/negative")]
    public void Honours_Invalid()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, double.NaN)    .Should().BeFalse();
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, -1.0)          .Should().BeFalse();
        TeluguVoiceBeatBudgetMatrix.HonoursBeat(r, double.PositiveInfinity).Should().BeFalse();
    }

    // ───────────────────────── Plan branches ──────────────────────────────

    [Fact(DisplayName = Ns + " | Plan within-band → trim=0, pad=0, withinBand=true")]
    public void Plan_WithinBand()
    {
        var r    = TeluguVoiceBeatBudgetMatrix.For("T01");
        var plan = TeluguVoiceBeatBudgetMatrix.Plan(r, 0, 6.0);
        plan.WithinBand.Should().BeTrue();
        plan.TrimSec   .Should().Be(0.0);
        plan.PadSec    .Should().Be(0.0);
        plan.Reason    .Should().Contain(Ns).And.Contain("within-band");
    }

    [Fact(DisplayName = Ns + " | T02 plan @18s/beat → trim=12s (baseline-43 contract closure)")]
    public void Plan_T02_TrimBaselineClosure()
    {
        var r    = TeluguVoiceBeatBudgetMatrix.For("T02");
        var plan = TeluguVoiceBeatBudgetMatrix.Plan(r, 0, 18.0);
        plan.WithinBand.Should().BeFalse();
        plan.TrimSec   .Should().BeApproximately(12.0, 1e-9);
        plan.PadSec    .Should().Be(0.0);
        plan.Reason    .Should().Contain("trim-tail").And.Contain("T02");
    }

    [Fact(DisplayName = Ns + " | Plan pad branch when below band")]
    public void Plan_PadBranch()
    {
        var r    = TeluguVoiceBeatBudgetMatrix.For("T05");
        var plan = TeluguVoiceBeatBudgetMatrix.Plan(r, 0, 3.0); // target 9.0
        plan.WithinBand.Should().BeFalse();
        plan.TrimSec   .Should().Be(0.0);
        plan.PadSec    .Should().BeApproximately(6.0, 1e-9);
        plan.Reason    .Should().Contain("pad-silence");
    }

    [Fact(DisplayName = Ns + " | Plan total trim = total over-budget for T02 5 beats")]
    public void Plan_Total_T02_Reconverges_To_Target()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T02");
        double sumAfter = 0;
        for (int i = 0; i < r.BeatCount; i++)
        {
            var plan = TeluguVoiceBeatBudgetMatrix.Plan(r, i, 18.0);
            sumAfter += 18.0 - plan.TrimSec + plan.PadSec;
        }
        sumAfter.Should().BeApproximately(r.TotalTargetSec, 1e-9);
    }

    [Fact(DisplayName = Ns + " | Plan invalid beat index throws ArgumentOutOfRange")]
    public void Plan_BeatIndex_Invalid()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        Action neg = () => TeluguVoiceBeatBudgetMatrix.Plan(r, -1, 6.0);
        Action big = () => TeluguVoiceBeatBudgetMatrix.Plan(r, 5,  6.0);
        neg.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
        big.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | Plan rejects NaN/negative observed")]
    public void Plan_Observed_Invalid()
    {
        var r = TeluguVoiceBeatBudgetMatrix.For("T01");
        Action nan = () => TeluguVoiceBeatBudgetMatrix.Plan(r, 0, double.NaN);
        Action neg = () => TeluguVoiceBeatBudgetMatrix.Plan(r, 0, -1.0);
        nan.Should().Throw<ArgumentOutOfRangeException>();
        neg.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static VoiceTrackManifestReceipt DraftReceipt(string storyId, double obsPerBeat)
    {
        var row     = TeluguVoiceBeatBudgetMatrix.For(storyId);
        var obs     = string.Join(",", Enumerable.Repeat(
            obsPerBeat.ToString("F4", CultureInfo.InvariantCulture), row.BeatCount));
        var plans   = new List<string>();
        double sum  = 0;
        for (int i = 0; i < row.BeatCount; i++)
        {
            var p = TeluguVoiceBeatBudgetMatrix.Plan(row, i, obsPerBeat);
            plans.Add("trim=" + p.TrimSec.ToString("F4", CultureInfo.InvariantCulture)
                   + "|pad=" + p.PadSec .ToString("F4", CultureInfo.InvariantCulture));
            sum += obsPerBeat - p.TrimSec + p.PadSec;
        }
        var mp3 = Blake2bHash.Hash(Encoding.UTF8.GetBytes("mp3:" + storyId + ":" + obs), 32);

        return new VoiceTrackManifestReceipt(
            Schema:                      VoiceTrackManifestReceipt.SchemaTag,
            StoryId:                     row.StoryId,
            Tier:                        row.Tier,
            Language:                    TeluguVoiceBeatBudgetMatrix.Language,
            BeatCount:                   row.BeatCount,
            PerBeatTargetSec:            row.PerBeatTargetSec,
            PerBeatToleranceSec:         row.PerBeatToleranceSec,
            TotalTargetSec:              row.TotalTargetSec,
            TotalActualSec:              sum,
            PerBeatObservedCanonicalCsv: obs,
            PerBeatPlanCanonicalCsv:     string.Join(";", plans),
            FinalMp3HashBlake2b:         Convert.ToHexString(mp3.Digest),
            GeneratedAtUtcIso:           "2026-05-14T00:00:00Z",
            OperatorId:                  "ops-charter",
            ContentHashBlake2b:          "",
            SignatureHex:                "");
    }

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.voice-track.manifest.v1)")]
    public void Schema_Pinned()
        => VoiceTrackManifestReceipt.SchemaTag.Should().Be("cinema.voice-track.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.phase2.telugu-voice)")]
    public void Signer_Ns_Pinned()
        => VoiceTrackManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = VoiceTrackManifestReceiptSigner.Sign(DraftReceipt("T02", 18.0), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        VoiceTrackManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered TotalActualSec fails verify")]
    public void Tampered_Total_Fails()
    {
        var signed   = VoiceTrackManifestReceiptSigner.Sign(DraftReceipt("T02", 6.0), D, E, N);
        var tampered = signed with { TotalActualSec = 99.0 };
        VoiceTrackManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered PerBeatPlanCanonicalCsv fails verify")]
    public void Tampered_Plan_Fails()
    {
        var signed   = VoiceTrackManifestReceiptSigner.Sign(DraftReceipt("T02", 18.0), D, E, N);
        var tampered = signed with { PerBeatPlanCanonicalCsv = "trim=0|pad=0" };
        VoiceTrackManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered FinalMp3HashBlake2b fails verify")]
    public void Tampered_Mp3_Fails()
    {
        var signed   = VoiceTrackManifestReceiptSigner.Sign(DraftReceipt("T02", 18.0), D, E, N);
        var tampered = signed with { FinalMp3HashBlake2b = "deadbeef" };
        VoiceTrackManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => VoiceTrackManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails()
        => VoiceTrackManifestReceiptSigner.Verify(DraftReceipt("T02", 6.0), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => VoiceTrackManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = VoiceTrackManifestReceiptSigner.CanonicalJson(DraftReceipt("T05", 9.0));
        var b = VoiceTrackManifestReceiptSigner.CanonicalJson(DraftReceipt("T05", 9.0));
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | TELUGU_VOICE_RUNBOOK.md exists + lists every story + perBeat + triggers")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "TELUGU_VOICE_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.voice-track.manifest.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother proceed p2.4 telugu voice");
        text.Should().Contain("brother lock p2.4 telugu voice done");
        text.Should().Contain("brother lock phase 2 cinema first done");
        foreach (var row in TeluguVoiceBeatBudgetMatrix.Rows)
            text.Should().Contain(row.StoryId, Ns + "|runbook-missing-" + row.StoryId);
    }

    [Fact(DisplayName = Ns + " | runbook honest-defers T02 closure to P2.7")]
    public void Runbook_T02_Deferred_To_P27()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "TELUGU_VOICE_RUNBOOK.md"));
        text.Should().Contain("P2.7");
        text.Should().Contain("T02");
        text.Should().Contain("does NOT close at P2.4");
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
