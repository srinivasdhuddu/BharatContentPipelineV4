// P2.6 — Tests for StorySceneRigBindingMatrix +
// KrishnaRigInstantiationReceipt. Reason-trace Ns:
// cinema.phase2.krishna-rig.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
// P-CLEAN S6: `using SharedLibrary.Identity;` removed (the legacy
// KrishnaIdentityRig moved to DustForTheCinemaOS/CharacterBranches/).
// The T07_Identity_Covered test below was also removed for the same reason.
// This entire test file moves to Dust in S7 alongside the KrishnaRig matrix.
using SharedLibrary.Intelligence.Runtime.Action.V1;
using SharedLibrary.KrishnaRig;
using SharedLibrary.Receipts;
using SharedLibrary.Storyboard;
using Xunit;

namespace IntegrationTests.KrishnaRig;

[Trait("Phase", "Phase2-P2.6-KrishnaRig")]
public sealed class StorySceneRigBindingMatrixTests
{
    public const string Ns = "cinema.phase2.krishna-rig";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Matrix shape ───────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 13 rows pinned (T01..T13)")]
    public void Has_13_Rows()
    {
        StorySceneRigBindingMatrix.Rows.Length.Should().Be(13);
        StorySceneRigBindingMatrix.CanonicalStoryIds.Length.Should().Be(13);
    }

    [Fact(DisplayName = Ns + " | CanonicalActorIds = 6 sorted Ordinal (arjuna..narrator)")]
    public void Canonical_Actors()
    {
        var sorted = StorySceneRigBindingMatrix.CanonicalActorIds
            .OrderBy(a => a, StringComparer.Ordinal).ToArray();
        StorySceneRigBindingMatrix.CanonicalActorIds.Should().Equal(sorted);
        StorySceneRigBindingMatrix.CanonicalActorIds.Length.Should().Be(6);
        StorySceneRigBindingMatrix.CanonicalActorIds.Should().Contain(
            new[] { "arjuna", "child", "guest", "host", "krishna", "narrator" });
    }

    [Fact(DisplayName = Ns + " | CanonicalPoseTags = 5 sorted Ordinal")]
    public void Canonical_Poses()
    {
        var sorted = StorySceneRigBindingMatrix.CanonicalPoseTags
            .OrderBy(p => p, StringComparer.Ordinal).ToArray();
        StorySceneRigBindingMatrix.CanonicalPoseTags.Should().Equal(sorted);
        StorySceneRigBindingMatrix.CanonicalPoseTags.Length.Should().Be(5);
        StorySceneRigBindingMatrix.CanonicalPoseTags.Should().Contain(
            new[] { "blessing", "gesturing", "idle", "listening", "speaking" });
    }

    [Fact(DisplayName = Ns + " | RigName anchored to DefaultBipedRig (bcp-biped-default-v1)")]
    public void RigName_Anchored()
    {
        StorySceneRigBindingMatrix.RigName.Should().Be(DefaultBipedRig.RigName);
        StorySceneRigBindingMatrix.RigName.Should().Be("bcp-biped-default-v1");
    }

    [Fact(DisplayName = Ns + " | BoneCount = 17 (matches DefaultBipedRig.Build().Bones.Length)")]
    public void Bone_Count()
    {
        StorySceneRigBindingMatrix.BoneCount.Should().Be(17);
        DefaultBipedRig.Build().Bones.Length.Should().Be(17);
    }

    [Fact(DisplayName = Ns + " | CanonicalStoryIds sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = StorySceneRigBindingMatrix.CanonicalStoryIds
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        StorySceneRigBindingMatrix.CanonicalStoryIds.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | unknown StoryId throws Ns-prefixed KeyNotFound")]
    public void Unknown_Throws()
    {
        Action act = () => StorySceneRigBindingMatrix.For("T99");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Theory(DisplayName = Ns + " | per-story (tier, shotCount) pinned + actor.Length == pose.Length")]
    [InlineData("T01", "A",  5)]
    [InlineData("T02", "A",  5)]
    [InlineData("T03", "A",  5)]
    [InlineData("T04", "B",  8)]
    [InlineData("T05", "B", 10)]
    [InlineData("T06", "B",  8)]
    [InlineData("T07", "C",  5)]
    [InlineData("T08", "C",  5)]
    [InlineData("T09", "C",  5)]
    [InlineData("T10", "C",  5)]
    [InlineData("T11", "C",  5)]
    [InlineData("T12", "C",  5)]
    [InlineData("T13", "C",  5)]
    public void Per_Story_Contract(string id, string tier, int shots)
    {
        var r = StorySceneRigBindingMatrix.For(id);
        r.Tier.Should().Be(tier);
        r.PerShotActorIds.Length.Should().Be(shots);
        r.PerShotPoseTags.Length.Should().Be(shots);
    }

    // ───────────────────────── Cross-matrix alignment ─────────────────────

    [Theory(DisplayName = Ns + " | P2.3 storyboard shot-count alignment")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void P2_3_ShotCount_Alignment(string id)
    {
        var rig   = StorySceneRigBindingMatrix.For(id);
        var board = StoryboardShotMatrix.For(id);
        rig.PerShotActorIds.Length.Should().Be(board.ShotCount,
            Ns + "|shot-mismatch-actor-" + id);
        rig.PerShotPoseTags.Length.Should().Be(board.ShotCount,
            Ns + "|shot-mismatch-pose-" + id);
    }

    [Theory(DisplayName = Ns + " | every per-shot actor is in P2.3 ActorCast for that row")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Actors_Subset_Of_P2_3_Cast(string id)
    {
        var rig   = StorySceneRigBindingMatrix.For(id);
        var board = StoryboardShotMatrix.For(id);
        foreach (var actor in rig.PerShotActorIds.Distinct(StringComparer.Ordinal))
            board.ActorCast.Should().Contain(actor,
                Ns + "|cast-mismatch|story=" + id + "|actor=" + actor);
    }

    [Fact(DisplayName = Ns + " | every per-shot actor drawn from CanonicalActorIds")]
    public void Every_Actor_In_Vocab()
    {
        foreach (var row in StorySceneRigBindingMatrix.Rows)
        foreach (var a in row.PerShotActorIds)
            StorySceneRigBindingMatrix.CanonicalActorIds.Should().Contain(a,
                Ns + "|unknown-actor|story=" + row.StoryId + "|actor=" + a);
    }

    [Fact(DisplayName = Ns + " | every per-shot pose drawn from CanonicalPoseTags")]
    public void Every_Pose_In_Vocab()
    {
        foreach (var row in StorySceneRigBindingMatrix.Rows)
        foreach (var p in row.PerShotPoseTags)
            StorySceneRigBindingMatrix.CanonicalPoseTags.Should().Contain(p,
                Ns + "|unknown-pose|story=" + row.StoryId + "|pose=" + p);
    }

    // ───────────────────────── Bind() ─────────────────────────────────────

    [Fact(DisplayName = Ns + " | Bind returns SceneRigInstantiation with Ns-prefix reason + biped anchors")]
    public void Bind_Reason()
    {
        var b = StorySceneRigBindingMatrix.Bind("T01", 0);
        b.StoryId.Should().Be("T01");
        b.ShotIndex.Should().Be(0);
        b.ActorId.Should().Be("narrator");
        b.PoseTag.Should().Be("speaking");
        b.RigName.Should().Be("bcp-biped-default-v1");
        b.BoneCount.Should().Be(17);
        b.AnchorAtWorldOrigin.Should().BeTrue();
        b.Reason.Should().Contain(Ns).And.Contain("bind")
                .And.Contain("T01").And.Contain("narrator")
                .And.Contain("bcp-biped-default-v1");
    }

    [Theory(DisplayName = Ns + " | Bind T07 mythology dialogue (narrator → arjuna → krishna → arjuna → krishna)")]
    [InlineData(0, "narrator", "speaking")]
    [InlineData(1, "arjuna",   "listening")]
    [InlineData(2, "krishna",  "blessing")]
    [InlineData(3, "arjuna",   "gesturing")]
    [InlineData(4, "krishna",  "blessing")]
    public void Bind_T07_Sequence(int shotIndex, string actor, string pose)
    {
        var b = StorySceneRigBindingMatrix.Bind("T07", shotIndex);
        b.ActorId.Should().Be(actor);
        b.PoseTag.Should().Be(pose);
    }

    [Theory(DisplayName = Ns + " | Bind T05 podcast alternating host/guest across 10 shots")]
    [InlineData(0, "host")]
    [InlineData(1, "guest")]
    [InlineData(2, "host")]
    [InlineData(3, "guest")]
    [InlineData(4, "host")]
    [InlineData(5, "guest")]
    [InlineData(6, "host")]
    [InlineData(7, "guest")]
    [InlineData(8, "host")]
    [InlineData(9, "guest")]
    public void Bind_T05_AlternatingPattern(int shotIndex, string actor)
    {
        var b = StorySceneRigBindingMatrix.Bind("T05", shotIndex);
        b.ActorId.Should().Be(actor);
    }

    [Fact(DisplayName = Ns + " | Bind out-of-range shot index throws ArgumentOutOfRange (Ns-prefix)")]
    public void Bind_OutOfRange_Throws()
    {
        Action neg = () => StorySceneRigBindingMatrix.Bind("T01", -1);
        Action big = () => StorySceneRigBindingMatrix.Bind("T01", 5);
        neg.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
        big.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | Bind T04 storytelling all 8 shots succeed with narrator")]
    public void Bind_T04_AllShots()
    {
        for (int i = 0; i < 8; i++)
        {
            var b = StorySceneRigBindingMatrix.Bind("T04", i);
            b.ActorId.Should().Be("narrator");
            b.BoneCount.Should().Be(17);
        }
    }

    // P-CLEAN S6: T07_Identity_Covered test removed; it crosschecked the
    // POC reference-face roster against the POC scene-rig palette — both
    // POC. The full test file is scheduled to migrate to Dust in S7 with
    // the KrishnaRig matrix source.

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static KrishnaRigInstantiationReceipt DraftReceipt(string storyId)
    {
        var row     = StorySceneRigBindingMatrix.For(storyId);
        var aCsv    = string.Join(",", row.PerShotActorIds);
        var pCsv    = string.Join(",", row.PerShotPoseTags);
        var aDist   = string.Join(",", row.PerShotActorIds
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal));
        var pDist   = string.Join(",", row.PerShotPoseTags
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal));
        return new KrishnaRigInstantiationReceipt(
            Schema:                       KrishnaRigInstantiationReceipt.SchemaTag,
            StoryId:                      row.StoryId,
            Tier:                         row.Tier,
            RigName:                      StorySceneRigBindingMatrix.RigName,
            BoneCount:                    StorySceneRigBindingMatrix.BoneCount,
            ShotCount:                    row.PerShotActorIds.Length,
            PerShotActorIdsCanonicalCsv:  aCsv,
            PerShotPoseTagsCanonicalCsv:  pCsv,
            DistinctActorIdsCanonicalCsv: aDist,
            DistinctPoseTagsCanonicalCsv: pDist,
            GeneratedAtUtcIso:            "2026-05-14T00:00:00Z",
            OperatorId:                   "ops-charter",
            ContentHashBlake2b:           "",
            SignatureHex:                 "");
    }

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.krishna-rig.manifest.v1)")]
    public void Schema_Pinned()
        => KrishnaRigInstantiationReceipt.SchemaTag.Should().Be("cinema.krishna-rig.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.phase2.krishna-rig)")]
    public void Signer_Ns_Pinned()
        => KrishnaRigInstantiationReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = KrishnaRigInstantiationReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        KrishnaRigInstantiationReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered PerShotActorIdsCanonicalCsv fails verify")]
    public void Tampered_Actors_Fails()
    {
        var signed   = KrishnaRigInstantiationReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        var tampered = signed with { PerShotActorIdsCanonicalCsv = "narrator,narrator,narrator,narrator,narrator" };
        KrishnaRigInstantiationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered PerShotPoseTagsCanonicalCsv fails verify")]
    public void Tampered_Poses_Fails()
    {
        var signed   = KrishnaRigInstantiationReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        var tampered = signed with { PerShotPoseTagsCanonicalCsv = "idle,idle,idle,idle,idle" };
        KrishnaRigInstantiationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered BoneCount fails verify")]
    public void Tampered_BoneCount_Fails()
    {
        var signed   = KrishnaRigInstantiationReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { BoneCount = 99 };
        KrishnaRigInstantiationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered RigName fails verify")]
    public void Tampered_RigName_Fails()
    {
        var signed   = KrishnaRigInstantiationReceiptSigner.Sign(DraftReceipt("T02"), D, E, N);
        var tampered = signed with { RigName = "rogue-rig-v0" };
        KrishnaRigInstantiationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => KrishnaRigInstantiationReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails()
        => KrishnaRigInstantiationReceiptSigner.Verify(DraftReceipt("T02"), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => KrishnaRigInstantiationReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = KrishnaRigInstantiationReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        var b = KrishnaRigInstantiationReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | KRISHNA_RIG_RUNBOOK.md exists + lists every story + actor + pose + triggers")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "KRISHNA_RIG_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.krishna-rig.manifest.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother proceed p2.6 krishna rig live");
        text.Should().Contain("brother lock p2.6 krishna rig live");
        text.Should().Contain("brother lock phase 2 cinema first done");
        text.Should().Contain("bcp-biped-default-v1");
        text.Should().Contain("17 bones");
        foreach (var row in StorySceneRigBindingMatrix.Rows)
            text.Should().Contain(row.StoryId, Ns + "|runbook-missing-" + row.StoryId);
        foreach (var a in StorySceneRigBindingMatrix.CanonicalActorIds)
            text.Should().Contain(a, Ns + "|runbook-missing-actor-" + a);
        foreach (var p in StorySceneRigBindingMatrix.CanonicalPoseTags)
            text.Should().Contain(p, Ns + "|runbook-missing-pose-" + p);
    }

    [Fact(DisplayName = Ns + " | runbook defers Blender invocation to P2.7 and composer to P2.8")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "KRISHNA_RIG_RUNBOOK.md"));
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
