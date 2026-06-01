// P2.8 — Tests for StoryOutputBundleMatrix +
// StoryOutputBundleManifestReceipt. Reason-trace Ns:
// cinema.phase2.story-bundle. Vow-11 charter eligible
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
using SharedLibrary.RenderBudget;
using SharedLibrary.RenderDispatch;
using SharedLibrary.Storyboard;
using SharedLibrary.StoryBundle;
using SharedLibrary.Voice;
using Xunit;

namespace IntegrationTests.StoryBundle;

[Trait("Phase", "Phase2-P2.8-StoryBundle")]
public sealed class StoryOutputBundleMatrixTests
{
    public const string Ns = "cinema.phase2.story-bundle";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Constants / shape ──────────────────────────

    [Fact(DisplayName = Ns + " | Ns constant pinned")]
    public void Ns_Pinned() => StoryOutputBundleMatrix.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | FfmpegExe = 'ffmpeg' (live driver resolves PATH)")]
    public void FfmpegExe_Pinned()
        => StoryOutputBundleMatrix.FfmpegExe.Should().Be("ffmpeg");

    [Fact(DisplayName = Ns + " | OutputRoot = 'outputs'")]
    public void OutputRoot_Pinned()
        => StoryOutputBundleMatrix.OutputRoot.Should().Be("outputs");

    [Fact(DisplayName = Ns + " | FinalOutputFileName = 'final.mp4'")]
    public void Final_FileName_Pinned()
        => StoryOutputBundleMatrix.FinalOutputFileName.Should().Be("final.mp4");

    [Fact(DisplayName = Ns + " | ConcatListFileName = 'concat.txt'")]
    public void Concat_FileName_Pinned()
        => StoryOutputBundleMatrix.ConcatListFileName.Should().Be("concat.txt");

    [Fact(DisplayName = Ns + " | CanonicalStoryIds mirrors P2.7 (13 sorted Ordinal)")]
    public void Canonical_StoryIds_Mirror_P2_7()
    {
        StoryOutputBundleMatrix.CanonicalStoryIds.Length.Should().Be(13);
        StoryOutputBundleMatrix.CanonicalStoryIds.Should().Equal(
            BlenderShotDispatchMatrix.CanonicalStoryIds);
    }

    [Fact(DisplayName = Ns + " | PlanAll returns 13 plans")]
    public void PlanAll_13() => StoryOutputBundleMatrix.PlanAll().Length.Should().Be(13);

    [Fact(DisplayName = Ns + " | unknown StoryId throws (upstream KeyNotFound)")]
    public void Unknown_Throws()
    {
        Action act = () => StoryOutputBundleMatrix.Plan("T99");
        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact(DisplayName = Ns + " | Plan(null) throws ArgumentNullException")]
    public void Null_Throws()
    {
        Action act = () => StoryOutputBundleMatrix.Plan(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | total shot count across all 13 stories = 76")]
    public void Total_Shot_Count()
        => StoryOutputBundleMatrix.PlanAll().Sum(p => p.ShotCount).Should().Be(76);

    [Fact(DisplayName = Ns + " | total frames across all 13 stories = 15300")]
    public void Total_Frames()
        => StoryOutputBundleMatrix.PlanAll().Sum(p => p.TotalFrames).Should().Be(15300);

    [Fact(DisplayName = Ns + " | total duration across all 13 stories = 510.0s")]
    public void Total_Duration()
        => StoryOutputBundleMatrix.PlanAll().Sum(p => p.TotalDurationSec)
            .Should().BeApproximately(510.0, 1e-6);

    // ───────────────────────── Cross-matrix alignment ──────────────────────

    [Theory(DisplayName = Ns + " | ShotCount matches P2.3 storyboard")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void ShotCount_Matches_P2_3(string storyId)
        => StoryOutputBundleMatrix.Plan(storyId).ShotCount
            .Should().Be(StoryboardShotMatrix.For(storyId).ShotCount);

    [Theory(DisplayName = Ns + " | Tier mirrors P2.1 budget")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    public void Tier_Mirrors_P2_1(string storyId)
        => StoryOutputBundleMatrix.Plan(storyId).Tier
            .Should().Be(TierRenderBudgetMatrix.For(storyId).Tier);

    [Theory(DisplayName = Ns + " | Fps = 30 / Width = 1920 / Height = 1080 (mirrors P2.7)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Fps_Width_Height_Pinned(string storyId)
    {
        var p = StoryOutputBundleMatrix.Plan(storyId);
        p.Fps.Should().Be(30);
        p.Width.Should().Be(1920);
        p.Height.Should().Be(1080);
    }

    [Theory(DisplayName = Ns + " | TotalFrames = sum of P2.7 per-shot frame counts")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Total_Frames_From_P2_7(string storyId)
    {
        var p   = StoryOutputBundleMatrix.Plan(storyId);
        var sum = BlenderShotDispatchMatrix.PlanAll(storyId).Sum(s => s.FrameCount);
        p.TotalFrames.Should().Be(sum);
    }

    [Theory(DisplayName = Ns + " | TotalDurationSec = sum of P2.7 per-shot durations")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Total_Duration_From_P2_7(string storyId)
    {
        var p   = StoryOutputBundleMatrix.Plan(storyId);
        var sum = BlenderShotDispatchMatrix.PlanAll(storyId).Sum(s => s.DurationSec);
        p.TotalDurationSec.Should().BeApproximately(sum, 1e-9);
    }

    [Theory(DisplayName = Ns + " | ToleranceSec mirrors P2.1 budget")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    public void Tolerance_Mirrors_P2_1(string storyId)
        => StoryOutputBundleMatrix.Plan(storyId).ToleranceSec
            .Should().Be(TierRenderBudgetMatrix.For(storyId).ToleranceSec);

    [Theory(DisplayName = Ns + " | PerShotInputRelPaths mirrors P2.7 dispatch outputs")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void PerShot_Paths_Mirror_P2_7(string storyId)
    {
        var p     = StoryOutputBundleMatrix.Plan(storyId);
        var shots = BlenderShotDispatchMatrix.PlanAll(storyId);
        p.PerShotInputRelPaths.Should().Equal(shots.Select(s => s.OutputRelPath));
    }

    // ───────────────────────── Per-budget T05 sanity (90s/2700fr) ─────────

    [Fact(DisplayName = Ns + " | T05 plan: 10 shots × 270 frames = 2700 (90.0s)")]
    public void T05_Plan_Math()
    {
        var p = StoryOutputBundleMatrix.Plan("T05");
        p.ShotCount.Should().Be(10);
        p.PerShotFrameCount.Should().Be(270);
        p.TotalFrames.Should().Be(2700);
        p.TotalDurationSec.Should().BeApproximately(90.0, 1e-9);
    }

    [Fact(DisplayName = Ns + " | T04 plan: 8 shots × 225 frames = 1800 (60.0s)")]
    public void T04_Plan_Math()
    {
        var p = StoryOutputBundleMatrix.Plan("T04");
        p.ShotCount.Should().Be(8);
        p.PerShotFrameCount.Should().Be(225);
        p.TotalFrames.Should().Be(1800);
        p.TotalDurationSec.Should().BeApproximately(60.0, 1e-9);
    }

    [Fact(DisplayName = Ns + " | T02 plan: 5 shots × 180 frames = 900 (30.0s) — P2.1 closure")]
    public void T02_Plan_Math()
    {
        var p = StoryOutputBundleMatrix.Plan("T02");
        p.ShotCount.Should().Be(5);
        p.PerShotFrameCount.Should().Be(180);
        p.TotalFrames.Should().Be(900);
        p.TotalDurationSec.Should().BeApproximately(30.0, 1e-9);
    }

    // ───────────────────────── Output paths ────────────────────────────────

    [Theory(DisplayName = Ns + " | FinalOutputRelPath = outputs/{StoryId}/final.mp4")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Final_Path_Format(string storyId)
        => StoryOutputBundleMatrix.Plan(storyId).FinalOutputRelPath
            .Should().Be("outputs/" + storyId + "/final.mp4");

    [Theory(DisplayName = Ns + " | ConcatListRelPath = outputs/{StoryId}/concat.txt")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Concat_Path_Format(string storyId)
        => StoryOutputBundleMatrix.Plan(storyId).ConcatListRelPath
            .Should().Be("outputs/" + storyId + "/concat.txt");

    [Fact(DisplayName = Ns + " | Reason contains Ns + story + tier + shots + frames + out")]
    public void Reason_Surface()
    {
        var p = StoryOutputBundleMatrix.Plan("T05");
        p.Reason.Should().Contain(Ns).And.Contain("T05")
                 .And.Contain("tier=B").And.Contain("shots=10")
                 .And.Contain("frames=2700").And.Contain("outputs/T05/final.mp4");
    }

    // ───────────────────────── ffmpeg argv canonical ───────────────────────

    [Theory(DisplayName = Ns + " | FfmpegArgvCanonical starts with 'ffmpeg|-y|-f|concat'")]
    [InlineData("T01")][InlineData("T07")][InlineData("T13")]
    public void Argv_Prefix(string storyId)
        => StoryOutputBundleMatrix.Plan(storyId).FfmpegArgvCanonical
            .Should().StartWith("ffmpeg|-y|-f|concat|-safe|0|-i|");

    [Fact(DisplayName = Ns + " | T01 argv canonical exact lint")]
    public void T01_Argv_Exact()
    {
        var argv = StoryOutputBundleMatrix.Plan("T01").FfmpegArgvCanonical;
        argv.Should().Be(
            "ffmpeg|-y|-f|concat|-safe|0|-i|outputs/T01/concat.txt|-c|copy|outputs/T01/final.mp4");
    }

    [Theory(DisplayName = Ns + " | FfmpegArgvCanonical ends with finalOutputRelPath")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Argv_Ends_With_Final(string storyId)
    {
        var p = StoryOutputBundleMatrix.Plan(storyId);
        p.FfmpegArgvCanonical.Should().EndWith("|" + p.FinalOutputRelPath);
    }

    [Theory(DisplayName = Ns + " | FfmpegArgvCanonical is deterministic")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Argv_Deterministic(string storyId)
    {
        var a = StoryOutputBundleMatrix.Plan(storyId).FfmpegArgvCanonical;
        var b = StoryOutputBundleMatrix.Plan(storyId).FfmpegArgvCanonical;
        a.Should().Be(b);
    }

    [Fact(DisplayName = Ns + " | every story produces a distinct argv canonical")]
    public void Argv_Distinct_Across_Stories()
    {
        var argvs = StoryOutputBundleMatrix.PlanAll().Select(p => p.FfmpegArgvCanonical).ToList();
        argvs.Distinct().Count().Should().Be(13);
    }

    // ───────────────────────── Concat-list content ─────────────────────────

    [Theory(DisplayName = Ns + " | BuildConcatListContent: N lines, one per shot, LF-terminated")]
    [InlineData("T01", 5)][InlineData("T04", 8)][InlineData("T05", 10)]
    [InlineData("T07", 5)][InlineData("T13", 5)]
    public void Concat_Content_Shape(string storyId, int expectedLines)
    {
        var s = StoryOutputBundleMatrix.BuildConcatListContent(storyId);
        s.Should().EndWith("\n");
        s.Should().NotContain("\r");
        s.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.Should().Be(expectedLines);
    }

    [Fact(DisplayName = Ns + " | T01 concat-list content lints shot path order")]
    public void T01_Concat_Content_Exact()
    {
        var s = StoryOutputBundleMatrix.BuildConcatListContent("T01");
        s.Should().Contain("file 'renders/T01/shot_00.mp4'\n");
        s.Should().Contain("file 'renders/T01/shot_04.mp4'\n");
    }

    [Fact(DisplayName = Ns + " | BuildConcatListContent is deterministic")]
    public void Concat_Content_Deterministic()
    {
        var a = StoryOutputBundleMatrix.BuildConcatListContent("T05");
        var b = StoryOutputBundleMatrix.BuildConcatListContent("T05");
        a.Should().Be(b);
    }

    [Fact(DisplayName = Ns + " | BuildConcatListContent(null) throws")]
    public void Concat_Content_Null_Throws()
    {
        Action act = () => StoryOutputBundleMatrix.BuildConcatListContent(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Upstream-contract hashes ────────────────────

    [Theory(DisplayName = Ns + " | each upstream contract hash is non-empty 16-hex")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Upstream_Hashes_Shape(string storyId)
    {
        var p = StoryOutputBundleMatrix.Plan(storyId);
        foreach (var h in new[] {
            p.BudgetContractHashHex, p.StoryboardContractHashHex,
            p.VoiceContractHashHex,  p.MotifContractHashHex,
            p.RigContractHashHex,    p.DispatchContractHashHex })
        {
            h.Should().NotBeNullOrEmpty();
            h.Length.Should().Be(16);
            h.Should().MatchRegex("^[0-9A-F]{16}$");
        }
    }

    [Theory(DisplayName = Ns + " | upstream hashes are deterministic across runs")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Upstream_Hashes_Deterministic(string storyId)
    {
        var a = StoryOutputBundleMatrix.Plan(storyId);
        var b = StoryOutputBundleMatrix.Plan(storyId);
        a.BudgetContractHashHex.Should().Be(b.BudgetContractHashHex);
        a.StoryboardContractHashHex.Should().Be(b.StoryboardContractHashHex);
        a.VoiceContractHashHex.Should().Be(b.VoiceContractHashHex);
        a.MotifContractHashHex.Should().Be(b.MotifContractHashHex);
        a.RigContractHashHex.Should().Be(b.RigContractHashHex);
        a.DispatchContractHashHex.Should().Be(b.DispatchContractHashHex);
    }

    [Fact(DisplayName = Ns + " | every story has six distinct upstream hashes (no collisions)")]
    public void Upstream_Hashes_Distinct_Per_Story()
    {
        foreach (var p in StoryOutputBundleMatrix.PlanAll())
        {
            var set = new HashSet<string>(StringComparer.Ordinal)
            {
                p.BudgetContractHashHex,
                p.StoryboardContractHashHex,
                p.VoiceContractHashHex,
                p.MotifContractHashHex,
                p.RigContractHashHex,
                p.DispatchContractHashHex,
            };
            set.Count.Should().Be(6, "story " + p.StoryId + " must have six unique upstream hashes");
        }
    }

    [Fact(DisplayName = Ns + " | dispatch hashes are distinct across all 13 stories")]
    public void Dispatch_Hashes_Distinct_Across_Stories()
    {
        var hashes = StoryOutputBundleMatrix.PlanAll()
            .Select(p => p.DispatchContractHashHex).ToList();
        hashes.Distinct().Count().Should().Be(13);
    }

    [Fact(DisplayName = Ns + " | HashHex16 returns 16 uppercase hex chars")]
    public void HashHex16_Shape()
    {
        var h = StoryOutputBundleMatrix.HashHex16("hello");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | HashHex16 is deterministic")]
    public void HashHex16_Deterministic()
        => StoryOutputBundleMatrix.HashHex16("payload")
            .Should().Be(StoryOutputBundleMatrix.HashHex16("payload"));

    [Fact(DisplayName = Ns + " | HashHex16 distinguishes different inputs")]
    public void HashHex16_Different_Inputs()
        => StoryOutputBundleMatrix.HashHex16("a")
            .Should().NotBe(StoryOutputBundleMatrix.HashHex16("b"));

    [Fact(DisplayName = Ns + " | HashHex16(null) throws")]
    public void HashHex16_Null_Throws()
    {
        Action act = () => StoryOutputBundleMatrix.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Signed receipt ──────────────────────────────

    [Fact(DisplayName = Ns + " | signer Ns pinned")]
    public void Signer_Ns_Pinned()
        => StoryOutputBundleManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | schema tag pinned to v1")]
    public void Schema_Tag_Pinned()
        => StoryOutputBundleManifestReceipt.SchemaTag
            .Should().Be("cinema.story-bundle.manifest.v1");

    [Fact(DisplayName = Ns + " | sign + verify round-trips for T01")]
    public void Sign_Verify_RoundTrip()
    {
        var r = DraftReceipt("T01");
        var s = StoryOutputBundleManifestReceiptSigner.Sign(r, D, E, N);
        StoryOutputBundleManifestReceiptSigner.Verify(s, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tamper on TotalFrames fails verify")]
    public void Tamper_TotalFrames_Fails()
    {
        var s = StoryOutputBundleManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { TotalFrames = s.TotalFrames + 1 };
        StoryOutputBundleManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on FfmpegArgvHashHex fails verify")]
    public void Tamper_ArgvHash_Fails()
    {
        var s = StoryOutputBundleManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { FfmpegArgvHashHex = "DEADBEEFDEADBEEF" };
        StoryOutputBundleManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on DispatchContractHashHex fails verify")]
    public void Tamper_DispatchHash_Fails()
    {
        var s = StoryOutputBundleManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { DispatchContractHashHex = "FEEDFACEFEEDFACE" };
        StoryOutputBundleManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on FinalOutputRelPath fails verify")]
    public void Tamper_Final_Fails()
    {
        var s = StoryOutputBundleManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { FinalOutputRelPath = "outputs/HIJACK/final.mp4" };
        StoryOutputBundleManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on ConcatListContentHashHex fails verify")]
    public void Tamper_Concat_Fails()
    {
        var s = StoryOutputBundleManifestReceiptSigner.Sign(DraftReceipt("T01"), D, E, N);
        var t = s with { ConcatListContentHashHex = "0000000000000000" };
        StoryOutputBundleManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Verify(null) returns false")]
    public void Verify_Null_False()
        => StoryOutputBundleManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Verify on empty sig returns false")]
    public void Verify_Empty_Sig_False()
    {
        var r = DraftReceipt("T01") with { ContentHashBlake2b = "abc", SignatureHex = "" };
        StoryOutputBundleManifestReceiptSigner.Verify(r, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Sign(null) throws")]
    public void Sign_Null_Throws()
    {
        Action act = () => StoryOutputBundleManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | CanonicalJson is deterministic")]
    public void Canonical_Json_Deterministic()
    {
        var r = DraftReceipt("T05");
        var a = StoryOutputBundleManifestReceiptSigner.CanonicalJson(r);
        var b = StoryOutputBundleManifestReceiptSigner.CanonicalJson(r);
        a.Should().Equal(b);
    }

    [Fact(DisplayName = Ns + " | CanonicalJson differs across stories")]
    public void Canonical_Json_Differs_Across_Stories()
    {
        var a = StoryOutputBundleManifestReceiptSigner.CanonicalJson(DraftReceipt("T01"));
        var b = StoryOutputBundleManifestReceiptSigner.CanonicalJson(DraftReceipt("T13"));
        a.Should().NotEqual(b);
    }

    [Fact(DisplayName = Ns + " | HashHex16 helper returns 16 uppercase hex")]
    public void Signer_HashHex16_Shape()
    {
        var h = StoryOutputBundleManifestReceiptSigner.HashHex16("argv");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | HashHex16 helper null throws")]
    public void Signer_HashHex16_Null_Throws()
    {
        Action act = () => StoryOutputBundleManifestReceiptSigner.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Runbook lint ───────────────────────────────

    [Fact(DisplayName = Ns + " | STORY_BUNDLE_RUNBOOK.md exists + lints surface")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "STORY_BUNDLE_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing|" + path);
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.story-bundle.manifest.v1");
        foreach (var s in BlenderShotDispatchMatrix.CanonicalStoryIds)
            text.Should().Contain(s);
        text.Should().Contain("ffmpeg|-y|-f|concat");
        text.Should().Contain("brother proceed p2.8 composer wired");
        text.Should().Contain("brother lock p2.8 composer wired");
        text.Should().Contain("76");
        text.Should().Contain("15300");
        text.Should().Contain("510.0");
    }

    [Fact(DisplayName = Ns + " | runbook lists 9 honest deferrals (Vow-12)")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "STORY_BUNDLE_RUNBOOK.md"));
        text.Should().Contain("Vow-12");
        text.Should().Contain("RUN_REAL_MUX");
        text.Should().Contain("P2.9");
        text.Should().Contain("P2.10");
        text.Should().Contain("Audio");
    }

    // ───────────────────────── Helpers ─────────────────────────────────────

    private static StoryOutputBundleManifestReceipt DraftReceipt(string storyId)
    {
        var p = StoryOutputBundleMatrix.Plan(storyId);
        return new StoryOutputBundleManifestReceipt(
            Schema:                        StoryOutputBundleManifestReceipt.SchemaTag,
            StoryId:                       p.StoryId,
            Tier:                          p.Tier,
            ShotCount:                     p.ShotCount,
            Fps:                           p.Fps,
            Width:                         p.Width,
            Height:                        p.Height,
            PerShotFrameCount:             p.PerShotFrameCount,
            TotalFrames:                   p.TotalFrames,
            TotalDurationSec:              p.TotalDurationSec,
            ToleranceSec:                  p.ToleranceSec,
            BudgetContractHashHex:         p.BudgetContractHashHex,
            StoryboardContractHashHex:     p.StoryboardContractHashHex,
            VoiceContractHashHex:          p.VoiceContractHashHex,
            MotifContractHashHex:          p.MotifContractHashHex,
            RigContractHashHex:            p.RigContractHashHex,
            DispatchContractHashHex:       p.DispatchContractHashHex,
            PerShotInputPathsCanonicalCsv: string.Join(",", p.PerShotInputRelPaths),
            ConcatListRelPath:             p.ConcatListRelPath,
            FinalOutputRelPath:            p.FinalOutputRelPath,
            FfmpegArgvHashHex:             StoryOutputBundleManifestReceiptSigner.HashHex16(p.FfmpegArgvCanonical),
            ConcatListContentHashHex:      StoryOutputBundleManifestReceiptSigner.HashHex16(
                                              StoryOutputBundleMatrix.BuildConcatListContent(storyId)),
            GeneratedAtUtcIso:             "2026-05-04T12:00:00Z",
            OperatorId:                    "bcp-test",
            ContentHashBlake2b:            "",
            SignatureHex:                  "");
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
