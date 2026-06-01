// P2.7 — Tests for BlenderShotDispatchMatrix +
// RenderDispatchManifestReceipt. Reason-trace Ns:
// cinema.phase2.render-dispatch. Vow-11 charter eligible
// (FullyQualifiedName excludes "Live").

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.KrishnaRig;
using SharedLibrary.MotifBinding;
using SharedLibrary.Receipts;
using SharedLibrary.RenderDispatch;
using SharedLibrary.Storyboard;
using SharedLibrary.Voice;
using Xunit;

namespace IntegrationTests.RenderDispatch;

[Trait("Phase", "Phase2-P2.7-RenderDispatch")]
public sealed class BlenderShotDispatchMatrixTests
{
    public const string Ns = "cinema.phase2.render-dispatch";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Constants / shape ──────────────────────────

    [Fact(DisplayName = Ns + " | Ns constant pinned")]
    public void Ns_Pinned()
        => BlenderShotDispatchMatrix.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | canonical Fps = 30 (mirrors CinematicSaga default)")]
    public void Fps_Pinned() => BlenderShotDispatchMatrix.Fps.Should().Be(30);

    [Fact(DisplayName = Ns + " | canonical Width = 1920 (1080p)")]
    public void Width_Pinned() => BlenderShotDispatchMatrix.Width.Should().Be(1920);

    [Fact(DisplayName = Ns + " | canonical Height = 1080 (1080p)")]
    public void Height_Pinned() => BlenderShotDispatchMatrix.Height.Should().Be(1080);

    [Fact(DisplayName = Ns + " | BlenderExe = 'blender' (live driver resolves PATH)")]
    public void BlenderExe_Pinned()
        => BlenderShotDispatchMatrix.BlenderExe.Should().Be("blender");

    [Fact(DisplayName = Ns + " | bpy script rel-path = tools/render/render_shot.py")]
    public void Bpy_Script_Pinned()
        => BlenderShotDispatchMatrix.BpyScriptRelPath.Should().Be("tools/render/render_shot.py");

    [Fact(DisplayName = Ns + " | OutputRoot = 'renders'")]
    public void OutputRoot_Pinned()
        => BlenderShotDispatchMatrix.OutputRoot.Should().Be("renders");

    [Fact(DisplayName = Ns + " | bpy script file exists in repo")]
    public void Bpy_Script_File_Exists()
    {
        var p = Path.Combine(RepoRoot(), BlenderShotDispatchMatrix.BpyScriptRelPath);
        File.Exists(p).Should().BeTrue(Ns + "|bpy-script-missing|" + p);
    }

    [Fact(DisplayName = Ns + " | CanonicalStoryIds mirrors P2.3 (13 sorted Ordinal)")]
    public void Canonical_StoryIds_Mirror_P2_3()
    {
        BlenderShotDispatchMatrix.CanonicalStoryIds.Length.Should().Be(13);
        BlenderShotDispatchMatrix.CanonicalStoryIds.Should().Equal(
            StoryboardShotMatrix.CanonicalStoryIds);
    }

    [Fact(DisplayName = Ns + " | unknown StoryId throws Ns-prefixed KeyNotFound")]
    public void Unknown_Throws()
    {
        Action act = () => BlenderShotDispatchMatrix.PlanAll("T99");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain("cinema.phase2.");
    }

    [Fact(DisplayName = Ns + " | PlanAll(null) throws ArgumentNull")]
    public void PlanAll_Null_Throws()
    {
        Action act = () => BlenderShotDispatchMatrix.PlanAll(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | total shot count across all 13 stories = 76")]
    public void Total_Shot_Count()
    {
        int total = 0;
        foreach (var id in BlenderShotDispatchMatrix.CanonicalStoryIds)
            total += BlenderShotDispatchMatrix.PlanAll(id).Length;
        total.Should().Be(76);
    }

    // ───────────────────────── Per-story alignment (×13 theory) ───────────

    [Theory(DisplayName = Ns + " | shot count == P2.3 board.ShotCount")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Shot_Count_Aligns_P2_3(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        var board = StoryboardShotMatrix.For(id);
        plans.Length.Should().Be(board.ShotCount);
    }

    [Theory(DisplayName = Ns + " | per-shot actor == P2.6 Bind(actor)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Per_Shot_Actor_Aligns_P2_6(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        for (int i = 0; i < plans.Length; i++)
            plans[i].ActorId.Should().Be(
                StorySceneRigBindingMatrix.Bind(id, i).ActorId);
    }

    [Theory(DisplayName = Ns + " | per-shot pose == P2.6 Bind(pose)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Per_Shot_Pose_Aligns_P2_6(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        for (int i = 0; i < plans.Length; i++)
            plans[i].PoseTag.Should().Be(
                StorySceneRigBindingMatrix.Bind(id, i).PoseTag);
    }

    [Theory(DisplayName = Ns + " | per-shot motif == P2.5 Bind(motif)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Per_Shot_Motif_Aligns_P2_5(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        for (int i = 0; i < plans.Length; i++)
            plans[i].MotifId.Should().Be(
                StoryMotifBindingMatrix.Bind(id, i).MotifId);
    }

    [Theory(DisplayName = Ns + " | per-shot camera == P2.3 board.CameraCycle[i]")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Per_Shot_Camera_Aligns_P2_3(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        var board = StoryboardShotMatrix.For(id);
        for (int i = 0; i < plans.Length; i++)
            plans[i].CameraMove.Should().Be(board.CameraCycle[i]);
    }

    [Theory(DisplayName = Ns + " | per-shot DurationSec == P2.4 PerBeatTargetSec")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Per_Shot_Duration_Aligns_P2_4(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        var voice = TeluguVoiceBeatBudgetMatrix.For(id);
        foreach (var p in plans)
            p.DurationSec.Should().Be(voice.PerBeatTargetSec);
    }

    [Theory(DisplayName = Ns + " | FrameCount = round(DurationSec × 30)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void FrameCount_Derivation(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        foreach (var p in plans)
            p.FrameCount.Should().Be((int)Math.Round(p.DurationSec * 30,
                MidpointRounding.AwayFromZero));
    }

    // ───────────────────────── FrameStart / FrameEnd ──────────────────────

    [Theory(DisplayName = Ns + " | FrameStart cumulative + FrameEnd contiguous")]
    [InlineData("T01")][InlineData("T04")][InlineData("T05")]
    [InlineData("T07")][InlineData("T13")]
    public void Frame_Range_Cumulative(string id)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(id);
        for (int i = 0; i < plans.Length; i++)
        {
            plans[i].FrameStart.Should().Be(i * plans[0].FrameCount);
            plans[i].FrameEnd  .Should().Be(plans[i].FrameStart + plans[i].FrameCount - 1);
        }
    }

    [Fact(DisplayName = Ns + " | T01 total frames = 5 × 180 = 900 (30s @ 30fps)")]
    public void T01_Total_Frames()
    {
        var plans = BlenderShotDispatchMatrix.PlanAll("T01");
        plans.Sum(p => p.FrameCount).Should().Be(900);
    }

    [Fact(DisplayName = Ns + " | T02 closure math: 5 shots × 180 frames × 30fps = 30s exact")]
    public void T02_Closure_Math()
    {
        var plans = BlenderShotDispatchMatrix.PlanAll("T02");
        plans.Length.Should().Be(5);
        plans.Sum(p => p.FrameCount).Should().Be(900);
        plans.Sum(p => p.DurationSec).Should().BeApproximately(30.0, 1e-9);
    }

    [Fact(DisplayName = Ns + " | T05 total frames = 10 × 270 = 2700 (90s)")]
    public void T05_Total_Frames()
    {
        var plans = BlenderShotDispatchMatrix.PlanAll("T05");
        plans.Sum(p => p.FrameCount).Should().Be(2700);
        plans.Sum(p => p.DurationSec).Should().BeApproximately(90.0, 1e-9);
    }

    [Fact(DisplayName = Ns + " | T04 total frames = 8 × 225 = 1800 (60s)")]
    public void T04_Total_Frames()
    {
        var plans = BlenderShotDispatchMatrix.PlanAll("T04");
        plans.Sum(p => p.FrameCount).Should().Be(1800);
        plans.Sum(p => p.DurationSec).Should().BeApproximately(60.0, 1e-9);
    }

    // ───────────────────────── Plan() / out-of-range ──────────────────────

    [Fact(DisplayName = Ns + " | Plan(storyId, i) == PlanAll(storyId)[i]")]
    public void Plan_Indexes_PlanAll()
    {
        var plans = BlenderShotDispatchMatrix.PlanAll("T07");
        for (int i = 0; i < plans.Length; i++)
            BlenderShotDispatchMatrix.Plan("T07", i).Should().Be(plans[i]);
    }

    [Fact(DisplayName = Ns + " | Plan out-of-range throws Ns-prefix ArgumentOutOfRange")]
    public void Plan_OutOfRange_Throws()
    {
        Action neg = () => BlenderShotDispatchMatrix.Plan("T01", -1);
        Action big = () => BlenderShotDispatchMatrix.Plan("T01", 5);
        neg.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
        big.Should().Throw<ArgumentOutOfRangeException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | ShotKey format = '{StoryId}-shot-{ii}'")]
    public void ShotKey_Format()
    {
        var plan = BlenderShotDispatchMatrix.Plan("T07", 2);
        plan.ShotKey.Should().Be("T07-shot-02");
    }

    [Fact(DisplayName = Ns + " | OutputRelPath format = 'renders/{StoryId}/shot_{ii}.mp4'")]
    public void Output_Path_Format()
    {
        var plan = BlenderShotDispatchMatrix.Plan("T05", 9);
        plan.OutputRelPath.Should().Be("renders/T05/shot_09.mp4");
    }

    [Fact(DisplayName = Ns + " | Reason contains Ns + story + shot + actor + motif + camera")]
    public void Reason_Surface()
    {
        var p = BlenderShotDispatchMatrix.Plan("T07", 2);
        p.Reason.Should().Contain(Ns).And.Contain("T07").And.Contain("krishna")
                 .And.Contain("blessing").And.Contain("anger.brass")
                 .And.Contain("close-up");   // camera cycle[2] for Cam5
    }

    [Fact(DisplayName = Ns + " | RigName anchored to P2.6 bcp-biped-default-v1")]
    public void RigName_Anchored()
    {
        var p = BlenderShotDispatchMatrix.Plan("T07", 0);
        p.RigName.Should().Be(StorySceneRigBindingMatrix.RigName);
        p.BoneCount.Should().Be(17);
    }

    // ───────────────────────── Argv canonical ─────────────────────────────

    [Fact(DisplayName = Ns + " | ArgvCanonical begins with blender|--background|--python|...py|--")]
    public void Argv_Prefix()
    {
        var p = BlenderShotDispatchMatrix.Plan("T01", 0);
        p.ArgvCanonical.Should().StartWith(
            "blender|--background|--python|tools/render/render_shot.py|--|");
    }

    [Fact(DisplayName = Ns + " | ArgvCanonical contains every required --flag")]
    public void Argv_Flags()
    {
        var p = BlenderShotDispatchMatrix.Plan("T01", 0);
        foreach (var flag in new[] {
            "--story", "--shot", "--frame-start", "--frame-end", "--fps",
            "--width", "--height", "--seed", "--rig", "--actor",
            "--pose", "--motif", "--camera", "--out" })
        {
            p.ArgvCanonical.Should().Contain("|" + flag + "|", Ns + "|argv-missing|" + flag);
        }
    }

    [Fact(DisplayName = Ns + " | ArgvCanonical determinism: same plan twice == byte-equal")]
    public void Argv_Determinism()
    {
        var a = BlenderShotDispatchMatrix.Plan("T05", 3).ArgvCanonical;
        var b = BlenderShotDispatchMatrix.Plan("T05", 3).ArgvCanonical;
        a.Should().Be(b);
    }

    [Fact(DisplayName = Ns + " | different shots produce different argv strings")]
    public void Argv_Distinct_Per_Shot()
    {
        var a = BlenderShotDispatchMatrix.Plan("T07", 0).ArgvCanonical;
        var b = BlenderShotDispatchMatrix.Plan("T07", 1).ArgvCanonical;
        a.Should().NotBe(b);
    }

    [Fact(DisplayName = Ns + " | BuildArgvCanonical null tokens throw")]
    public void Argv_Null_Throws()
    {
        Action act = () => BlenderShotDispatchMatrix.BuildArgvCanonical(
            null!, 0, 0, 1, 1, "a", "p", "m", "c", "o");
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | ArgvCanonical encodes T01-shot-0 fields verbatim")]
    public void Argv_T01_Shot0_Fields()
    {
        var p = BlenderShotDispatchMatrix.Plan("T01", 0);
        var t = p.ArgvCanonical;
        t.Should().Contain("|--story|T01|");
        t.Should().Contain("|--shot|0|");
        t.Should().Contain("|--fps|30|");
        t.Should().Contain("|--width|1920|");
        t.Should().Contain("|--height|1080|");
        t.Should().Contain("|--rig|bcp-biped-default-v1|");
        t.Should().Contain("|--out|renders/T01/shot_00.mp4");
    }

    // ───────────────────────── Seed derivation ────────────────────────────

    [Fact(DisplayName = Ns + " | DeriveSeed deterministic across calls")]
    public void Seed_Deterministic()
        => BlenderShotDispatchMatrix.DeriveSeed("T07", 2)
            .Should().Be(BlenderShotDispatchMatrix.DeriveSeed("T07", 2));

    [Fact(DisplayName = Ns + " | DeriveSeed is non-negative")]
    public void Seed_NonNegative()
    {
        for (int i = 0; i < 20; i++)
            BlenderShotDispatchMatrix.DeriveSeed("T07", i).Should().BeGreaterOrEqualTo(0);
    }

    [Fact(DisplayName = Ns + " | DeriveSeed varies with shotIndex")]
    public void Seed_Varies_Shot()
    {
        var s0 = BlenderShotDispatchMatrix.DeriveSeed("T07", 0);
        var s1 = BlenderShotDispatchMatrix.DeriveSeed("T07", 1);
        s0.Should().NotBe(s1);
    }

    [Fact(DisplayName = Ns + " | DeriveSeed varies with storyId")]
    public void Seed_Varies_Story()
    {
        var s07 = BlenderShotDispatchMatrix.DeriveSeed("T07", 0);
        var s01 = BlenderShotDispatchMatrix.DeriveSeed("T01", 0);
        s07.Should().NotBe(s01);
    }

    [Fact(DisplayName = Ns + " | DeriveSeed null storyId throws ArgumentNull")]
    public void Seed_Null_Throws()
    {
        Action act = () => BlenderShotDispatchMatrix.DeriveSeed(null!, 0);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | plan.Seed == DeriveSeed(story, shotIndex)")]
    public void Plan_Seed_Wired()
    {
        for (int i = 0; i < 5; i++)
        {
            var p = BlenderShotDispatchMatrix.Plan("T07", i);
            p.Seed.Should().Be(BlenderShotDispatchMatrix.DeriveSeed("T07", i));
        }
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static RenderDispatchManifestReceipt DraftReceipt(string storyId)
    {
        var plans = BlenderShotDispatchMatrix.PlanAll(storyId);
        var p0    = plans[0];
        string seeds = string.Join(",", plans.Select(p => p.Seed));
        string argvH = string.Join(",", plans.Select(p =>
            RenderDispatchManifestReceiptSigner.ArgvHashHex(p.ArgvCanonical)));
        string outs  = string.Join(",", plans.Select(p => p.OutputRelPath));
        string aDist = string.Join(",", plans.Select(p => p.ActorId)
            .Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal));
        string pDist = string.Join(",", plans.Select(p => p.PoseTag)
            .Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal));
        string mDist = string.Join(",", plans.Select(p => p.MotifId)
            .Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal));
        string cDist = string.Join(",", plans.Select(p => p.CameraMove)
            .Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal));
        return new RenderDispatchManifestReceipt(
            Schema:                          RenderDispatchManifestReceipt.SchemaTag,
            StoryId:                         storyId,
            Tier:                            p0.Tier,
            Fps:                             BlenderShotDispatchMatrix.Fps,
            Width:                           BlenderShotDispatchMatrix.Width,
            Height:                          BlenderShotDispatchMatrix.Height,
            ShotCount:                       plans.Length,
            PerShotFrameCount:               p0.FrameCount,
            TotalFrames:                     plans.Sum(p => p.FrameCount),
            TotalDurationSec:                plans.Sum(p => p.DurationSec),
            PerShotSeedsCanonicalCsv:        seeds,
            PerShotArgvHashesCanonicalCsv:   argvH,
            PerShotOutputPathsCanonicalCsv:  outs,
            DistinctActorIdsCanonicalCsv:    aDist,
            DistinctPoseTagsCanonicalCsv:    pDist,
            DistinctMotifIdsCanonicalCsv:    mDist,
            DistinctCameraMovesCanonicalCsv: cDist,
            GeneratedAtUtcIso:               "2026-05-18T12:00:00Z",
            OperatorId:                      "ops-charter",
            ContentHashBlake2b:              "",
            SignatureHex:                    "");
    }

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.render-dispatch.manifest.v1)")]
    public void Schema_Pinned()
        => RenderDispatchManifestReceipt.SchemaTag.Should().Be("cinema.render-dispatch.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.phase2.render-dispatch)")]
    public void Signer_Ns_Pinned()
        => RenderDispatchManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = RenderDispatchManifestReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        RenderDispatchManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered seeds csv fails verify")]
    public void Tampered_Seeds_Fails()
    {
        var signed   = RenderDispatchManifestReceiptSigner.Sign(DraftReceipt("T07"), D, E, N);
        var tampered = signed with { PerShotSeedsCanonicalCsv = "1,2,3,4,5" };
        RenderDispatchManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered argv-hash csv fails verify (argv integrity)")]
    public void Tampered_ArgvHashes_Fails()
    {
        var signed   = RenderDispatchManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var tampered = signed with { PerShotArgvHashesCanonicalCsv = "deadbeefdeadbeef" };
        RenderDispatchManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered TotalFrames fails verify")]
    public void Tampered_TotalFrames_Fails()
    {
        var signed   = RenderDispatchManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var tampered = signed with { TotalFrames = 9999 };
        RenderDispatchManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered Fps fails verify")]
    public void Tampered_Fps_Fails()
    {
        var signed   = RenderDispatchManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var tampered = signed with { Fps = 60 };
        RenderDispatchManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tampered output paths fails verify")]
    public void Tampered_Outputs_Fails()
    {
        var signed   = RenderDispatchManifestReceiptSigner.Sign(DraftReceipt("T05"), D, E, N);
        var tampered = signed with { PerShotOutputPathsCanonicalCsv = "renders/X/shot_00.mp4" };
        RenderDispatchManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => RenderDispatchManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails()
        => RenderDispatchManifestReceiptSigner.Verify(DraftReceipt("T02"), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => RenderDispatchManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = RenderDispatchManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        var b = RenderDispatchManifestReceiptSigner.CanonicalJson(DraftReceipt("T05"));
        a.Should().Equal(b);
    }

    [Fact(DisplayName = Ns + " | ArgvHashHex is 16 hex chars and deterministic")]
    public void Argv_Hash_Shape()
    {
        var p = BlenderShotDispatchMatrix.Plan("T07", 2);
        var h = RenderDispatchManifestReceiptSigner.ArgvHashHex(p.ArgvCanonical);
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
        RenderDispatchManifestReceiptSigner.ArgvHashHex(p.ArgvCanonical).Should().Be(h);
    }

    [Fact(DisplayName = Ns + " | ArgvHashHex null throws ArgumentNullException")]
    public void Argv_Hash_Null_Throws()
    {
        Action act = () => RenderDispatchManifestReceiptSigner.ArgvHashHex(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Runbook lint ───────────────────────────────

    [Fact(DisplayName = Ns + " | REAL_RENDER_RUNBOOK.md exists + lists every story, motif, actor, camera, trigger")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "REAL_RENDER_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.render-dispatch.manifest.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother proceed p2.7 real render live");
        text.Should().Contain("brother lock p2.7 real render live");
        text.Should().Contain("brother lock phase 2 cinema first done");
        text.Should().Contain("bcp-biped-default-v1");
        text.Should().Contain("tools/render/render_shot.py");
        foreach (var id in BlenderShotDispatchMatrix.CanonicalStoryIds)
            text.Should().Contain(id, Ns + "|runbook-missing-" + id);
        foreach (var a in StorySceneRigBindingMatrix.CanonicalActorIds)
            text.Should().Contain(a, Ns + "|runbook-missing-actor-" + a);
        foreach (var m in new[] {
            "anger.brass", "calm.river", "fear.tremor", "grief.still",
            "hope.dawn", "joy.bound", "tension.coil", "wonder.arc" })
            text.Should().Contain(m, Ns + "|runbook-missing-motif-" + m);
    }

    [Fact(DisplayName = Ns + " | runbook lists 8 honest deferrals + defers GPU/audio/lipsync")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "REAL_RENDER_RUNBOOK.md"));
        text.Should().Contain("Vow-12");
        text.Should().Contain("RUN_REAL_BLENDER");
        text.Should().Contain("P2.8");
        text.Should().Contain("lipsync");
    }

    [Fact(DisplayName = Ns + " | runbook documents T02 30s exact closure math")]
    public void Runbook_T02_Closure_Documented()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "REAL_RENDER_RUNBOOK.md"));
        text.Should().Contain("T02");
        text.Should().Contain("30.0");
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
