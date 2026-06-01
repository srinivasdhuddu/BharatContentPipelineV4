// P2.5 — Tests for StoryMotifBindingMatrix +
// MotifBindingManifestReceipt. Reason-trace Ns:
// cinema.phase2.motif-binding.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.MotifAssets;
using SharedLibrary.MotifBinding;
using SharedLibrary.Receipts;
using SharedLibrary.Storyboard;
using Xunit;

namespace IntegrationTests.MotifBinding;

[Trait("Phase", "Phase2-P2.5-MotifBinding")]
public sealed class StoryMotifBindingMatrixTests
{
    public const string Ns = "cinema.phase2.motif-binding";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Matrix shape ───────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 13 rows pinned (T01..T13)")]
    public void Has_13_Rows()
    {
        StoryMotifBindingMatrix.Rows.Length.Should().Be(13);
        StoryMotifBindingMatrix.CanonicalStoryIds.Length.Should().Be(13);
    }

    [Fact(DisplayName = Ns + " | canonical motif vocabulary mirrors P1.10 exactly (8 ids sorted Ordinal)")]
    public void Canonical_Vocab_Mirrors_P1_10()
    {
        var p110 = MotifAssetManifest.CanonicalMotifIds
            .OrderBy(m => m, StringComparer.Ordinal).ToArray();
        StoryMotifBindingMatrix.CanonicalMotifIds.Should().Equal(p110);
        StoryMotifBindingMatrix.CanonicalMotifIds.Length.Should().Be(8);
    }

    [Fact(DisplayName = Ns + " | CanonicalStoryIds sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = StoryMotifBindingMatrix.CanonicalStoryIds
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        StoryMotifBindingMatrix.CanonicalStoryIds.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | unknown StoryId throws Ns-prefixed KeyNotFound")]
    public void Unknown_Throws()
    {
        Action act = () => StoryMotifBindingMatrix.For("T99");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Theory(DisplayName = Ns + " | per-story (tier, genre, baseMotif, shotCount) pinned")]
    [InlineData("T01", "A", "news",           "calm.river",   5)]
    [InlineData("T02", "A", "devotional",     "hope.dawn",    5)]
    [InlineData("T03", "A", "motivational",   "joy.bound",    5)]
    [InlineData("T04", "B", "storytelling",   "wonder.arc",   8)]
    [InlineData("T05", "B", "podcast",        "calm.river",  10)]
    [InlineData("T06", "B", "history",        "grief.still",  8)]
    [InlineData("T07", "C", "mythology",      "wonder.arc",   5)]
    [InlineData("T08", "C", "kids",           "joy.bound",    5)]
    [InlineData("T09", "C", "explainer",      "calm.river",   5)]
    [InlineData("T10", "C", "reflection",     "grief.still",  5)]
    [InlineData("T11", "C", "festival",       "joy.bound",    5)]
    [InlineData("T12", "C", "folk",           "hope.dawn",    5)]
    [InlineData("T13", "C", "children",       "joy.bound",    5)]
    public void Per_Story_Contract(string id, string tier, string genre, string baseMotif, int shots)
    {
        var r = StoryMotifBindingMatrix.For(id);
        r.Tier               .Should().Be(tier);
        r.Genre              .Should().Be(genre);
        r.BaseMotifId        .Should().Be(baseMotif);
        r.PerShotMotifIds.Length.Should().Be(shots);
    }

    // ───────────────────────── Cross-matrix alignment ─────────────────────

    [Theory(DisplayName = Ns + " | P2.3 storyboard shot-count alignment")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void P2_3_ShotCount_Alignment(string id)
    {
        var motif = StoryMotifBindingMatrix.For(id);
        var board = StoryboardShotMatrix.For(id);
        motif.PerShotMotifIds.Length.Should().Be(board.ShotCount,
            Ns + "|shot-mismatch-" + id);
    }

    [Fact(DisplayName = Ns + " | every per-shot motif drawn from P1.10 canonical vocabulary")]
    public void Every_Motif_In_Vocab()
    {
        foreach (var row in StoryMotifBindingMatrix.Rows)
        foreach (var m in row.PerShotMotifIds)
            StoryMotifBindingMatrix.CanonicalMotifIds.Should().Contain(m,
                Ns + "|unknown-motif|story=" + row.StoryId + "|motif=" + m);
    }

    [Fact(DisplayName = Ns + " | every BaseMotifId drawn from P1.10 canonical vocabulary")]
    public void Every_BaseMotif_In_Vocab()
    {
        foreach (var row in StoryMotifBindingMatrix.Rows)
            StoryMotifBindingMatrix.CanonicalMotifIds.Should().Contain(row.BaseMotifId,
                Ns + "|unknown-base-motif|story=" + row.StoryId);
    }

    // ───────────────────────── Bind() ─────────────────────────────────────

    [Fact(DisplayName = Ns + " | Bind returns ShotMotifBinding with Ns-prefix reason")]
    public void Bind_Reason()
    {
        var b = StoryMotifBindingMatrix.Bind("T01", 0);
        b.StoryId.Should().Be("T01");
        b.ShotIndex.Should().Be(0);
        b.MotifId.Should().Be("calm.river");
        b.Reason .Should().Contain(Ns).And.Contain("bind").And.Contain("T01");
    }

    [Theory(DisplayName = Ns + " | Bind T07 mythology arc (wonder/tension/anger/wonder/hope)")]
    [InlineData(0, "wonder.arc")]
    [InlineData(1, "tension.coil")]
    [InlineData(2, "anger.brass")]
    [InlineData(3, "wonder.arc")]
    [InlineData(4, "hope.dawn")]
    public void Bind_T07_Sequence(int shotIndex, string expected)
    {
        var b = StoryMotifBindingMatrix.Bind("T07", shotIndex);
        b.MotifId.Should().Be(expected);
    }

    [Fact(DisplayName = Ns + " | Bind out-of-range shot index throws ArgumentOutOfRange (Ns-prefix)")]
    public void Bind_OutOfRange_Throws()
    {
        Action neg = () => StoryMotifBindingMatrix.Bind("T01", -1);
        Action big = () => StoryMotifBindingMatrix.Bind("T01", 5);
        neg.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
        big.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | Bind T05 podcast all 10 shots succeed")]
    public void Bind_T05_AllShots()
    {
        for (int i = 0; i < 10; i++)
        {
            var b = StoryMotifBindingMatrix.Bind("T05", i);
            b.MotifId.Should().NotBeNullOrEmpty();
            StoryMotifBindingMatrix.CanonicalMotifIds.Should().Contain(b.MotifId);
        }
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static MotifBindingManifestReceipt DraftReceipt(string storyId)
    {
        var row    = StoryMotifBindingMatrix.For(storyId);
        var csv    = string.Join(",", row.PerShotMotifIds);
        var distinct = string.Join(",", row.PerShotMotifIds
            .Distinct(StringComparer.Ordinal)
            .OrderBy(m => m, StringComparer.Ordinal));
        return new MotifBindingManifestReceipt(
            Schema:                       MotifBindingManifestReceipt.SchemaTag,
            StoryId:                      row.StoryId,
            Tier:                         row.Tier,
            Genre:                        row.Genre,
            BaseMotifId:                  row.BaseMotifId,
            ShotCount:                    row.PerShotMotifIds.Length,
            PerShotMotifIdsCanonicalCsv:  csv,
            DistinctMotifIdsCanonicalCsv: distinct,
            GeneratedAtUtcIso:            "2026-05-14T00:00:00Z",
            OperatorId:                   "ops-charter",
            ContentHashBlake2b:           "",
            SignatureHex:                 "");
    }

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.motif-binding.manifest.v1)")]
    public void Schema_Pinned()
        => MotifBindingManifestReceipt.SchemaTag.Should().Be("cinema.motif-binding.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.phase2.motif-binding)")]
    public void Signer_Ns_Pinned()
        => MotifBindingManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = MotifBindingManifestReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        MotifBindingManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered PerShotMotifIdsCanonicalCsv fails verify")]
    public void Tampered_PerShot_Fails()
    {
        var signed   = MotifBindingManifestReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        var tampered = signed with { PerShotMotifIdsCanonicalCsv = "calm.river,calm.river,calm.river,calm.river,calm.river" };
        MotifBindingManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered BaseMotifId fails verify")]
    public void Tampered_Base_Fails()
    {
        var signed   = MotifBindingManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { BaseMotifId = "anger.brass" };
        MotifBindingManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered ShotCount fails verify")]
    public void Tampered_ShotCount_Fails()
    {
        var signed   = MotifBindingManifestReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { ShotCount = 99 };
        MotifBindingManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => MotifBindingManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails()
        => MotifBindingManifestReceiptSigner.Verify(DraftReceipt("T02"), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => MotifBindingManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = MotifBindingManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        var b = MotifBindingManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | MOTIF_BINDING_RUNBOOK.md exists + lists every story + motif + triggers")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "MOTIF_BINDING_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.motif-binding.manifest.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother proceed p2.5 motif binding");
        text.Should().Contain("brother lock p2.5 motif binding done");
        text.Should().Contain("brother lock phase 2 cinema first done");
        foreach (var row in StoryMotifBindingMatrix.Rows)
            text.Should().Contain(row.StoryId, Ns + "|runbook-missing-" + row.StoryId);
        foreach (var m in StoryMotifBindingMatrix.CanonicalMotifIds)
            text.Should().Contain(m, Ns + "|runbook-missing-motif-" + m);
    }

    [Fact(DisplayName = Ns + " | runbook defers audio resolution to P2.7 and composer to P2.8")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "MOTIF_BINDING_RUNBOOK.md"));
        text.Should().Contain("P2.7");
        text.Should().Contain("P2.8");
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
