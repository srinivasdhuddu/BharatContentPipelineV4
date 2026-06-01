// P2.10 — Tests for T01FirstOutputMatrix +
// T01FirstOutputManifestReceipt. Reason-trace Ns:
// cinema.phase2.t01-first-output. Vow-11 charter eligible.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.FirstOutput;
using SharedLibrary.LegalGate;
using SharedLibrary.Receipts;
using SharedLibrary.RenderDispatch;
using SharedLibrary.StoryBundle;
using Xunit;

namespace IntegrationTests.FirstOutput;

[Trait("Phase", "Phase2-P2.10-T01FirstOutput")]
public sealed class T01FirstOutputMatrixTests
{
    public const string Ns = "cinema.phase2.t01-first-output";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Constants / shape ──────────────────────────

    [Fact(DisplayName = Ns + " | Ns constant pinned")]
    public void Ns_Pinned() => T01FirstOutputMatrix.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | StoryId = 'T01'")]
    public void StoryId_Pinned() => T01FirstOutputMatrix.StoryId.Should().Be("T01");

    [Fact(DisplayName = Ns + " | step-kind constants pinned")]
    public void StepKinds_Pinned()
    {
        T01FirstOutputMatrix.StepKindGate.Should().Be("gate");
        T01FirstOutputMatrix.StepKindShot.Should().Be("shot");
        T01FirstOutputMatrix.StepKindMux.Should().Be("mux");
    }

    // ───────────────────────── Plan shape ─────────────────────────────────

    [Fact(DisplayName = Ns + " | Plan returns non-null with T01 + Tier A")]
    public void Plan_Shape()
    {
        var p = T01FirstOutputMatrix.Plan();
        p.StoryId.Should().Be("T01");
        p.Tier.Should().Be("A");
    }

    [Fact(DisplayName = Ns + " | PerShotDispatchPlans.Length = 5 (T01 storyboard)")]
    public void Five_Shots()
        => T01FirstOutputMatrix.Plan().PerShotDispatchPlans.Length.Should().Be(5);

    [Fact(DisplayName = Ns + " | PerShotDispatchPlans mirror P2.7 PlanAll('T01')")]
    public void Shots_Mirror_P2_7()
        => T01FirstOutputMatrix.Plan().PerShotDispatchPlans
            .Should().Equal(BlenderShotDispatchMatrix.PlanAll("T01"));

    [Fact(DisplayName = Ns + " | OrchestrationStepCount = 7 (gate + 5 shots + mux)")]
    public void Step_Count()
        => T01FirstOutputMatrix.Plan().OrchestrationStepCount.Should().Be(7);

    [Fact(DisplayName = Ns + " | Steps.Length = OrchestrationStepCount")]
    public void Steps_Length()
    {
        var p = T01FirstOutputMatrix.Plan();
        p.Steps.Length.Should().Be(p.OrchestrationStepCount);
    }

    [Fact(DisplayName = Ns + " | step 1 = gate")]
    public void Step1_Gate()
    {
        var s = T01FirstOutputMatrix.Plan().Steps[0];
        s.Ordinal.Should().Be(1);
        s.Kind.Should().Be("gate");
        s.Key.Should().Be("T01");
    }

    [Theory(DisplayName = Ns + " | steps 2..6 are shot ordinals with sequential shot keys")]
    [InlineData(0, 2, "T01-shot-00")]
    [InlineData(1, 3, "T01-shot-01")]
    [InlineData(2, 4, "T01-shot-02")]
    [InlineData(3, 5, "T01-shot-03")]
    [InlineData(4, 6, "T01-shot-04")]
    public void Steps_Shots(int shotIdx, int ordinal, string expectedKey)
    {
        var s = T01FirstOutputMatrix.Plan().Steps[1 + shotIdx];
        s.Ordinal.Should().Be(ordinal);
        s.Kind.Should().Be("shot");
        s.Key.Should().Be(expectedKey);
    }

    [Fact(DisplayName = Ns + " | last step = mux with 'T01-mux' key")]
    public void Last_Step_Mux()
    {
        var p = T01FirstOutputMatrix.Plan();
        var s = p.Steps[^1];
        s.Ordinal.Should().Be(7);
        s.Kind.Should().Be("mux");
        s.Key.Should().Be("T01-mux");
    }

    [Fact(DisplayName = Ns + " | ExecutionOrderCanonical pipes gate then shots then mux")]
    public void Execution_Order_Canonical()
        => T01FirstOutputMatrix.Plan().ExecutionOrderCanonical
            .Should().Be("gate:T01|shot:T01-shot-00|shot:T01-shot-01|shot:T01-shot-02|shot:T01-shot-03|shot:T01-shot-04|mux:T01-mux");

    [Fact(DisplayName = Ns + " | step ordinals are 1..7 ascending")]
    public void Step_Ordinals_Ascending()
    {
        var ords = T01FirstOutputMatrix.Plan().Steps.Select(s => s.Ordinal).ToArray();
        ords.Should().Equal(1, 2, 3, 4, 5, 6, 7);
    }

    // ───────────────────────── Gate surface ───────────────────────────────

    [Fact(DisplayName = Ns + " | GatePublishAllowed = true (P1.14 covers all 6 cats)")]
    public void Gate_Allows()
        => T01FirstOutputMatrix.Plan().GatePublishAllowed.Should().BeTrue();

    [Fact(DisplayName = Ns + " | GatePrecheckHashHex mirrors gate content hash")]
    public void Gate_Hash_Mirrors()
    {
        var p     = T01FirstOutputMatrix.Plan();
        var gate  = LegalPublishGateMatrix.Plan("T01");
        var expected = T01FirstOutputMatrix.HashHex16(
            T01FirstOutputMatrix.GatePrecheckContent(gate));
        p.GatePrecheckHashHex.Should().Be(expected);
    }

    // ───────────────────────── Bundle surface ─────────────────────────────

    [Fact(DisplayName = Ns + " | ExpectedFinalOutputRelPath = outputs/T01/final.mp4")]
    public void Final_Output_Path()
        => T01FirstOutputMatrix.Plan().ExpectedFinalOutputRelPath
            .Should().Be("outputs/T01/final.mp4");

    [Fact(DisplayName = Ns + " | ExpectedConcatListRelPath = outputs/T01/concat.txt")]
    public void Concat_List_Path()
        => T01FirstOutputMatrix.Plan().ExpectedConcatListRelPath
            .Should().Be("outputs/T01/concat.txt");

    [Fact(DisplayName = Ns + " | ExpectedTotalFrames mirrors P2.8 T01 bundle")]
    public void Total_Frames_Mirror()
    {
        var p = T01FirstOutputMatrix.Plan();
        var b = StoryOutputBundleMatrix.Plan("T01");
        p.ExpectedTotalFrames.Should().Be(b.TotalFrames);
    }

    [Fact(DisplayName = Ns + " | ExpectedTotalDurationSec mirrors P2.8 T01 bundle")]
    public void Total_Duration_Mirror()
    {
        var p = T01FirstOutputMatrix.Plan();
        var b = StoryOutputBundleMatrix.Plan("T01");
        p.ExpectedTotalDurationSec.Should().Be(b.TotalDurationSec);
    }

    [Fact(DisplayName = Ns + " | BundlePlanHashHex mirrors P2.9 bundle content hash")]
    public void Bundle_Hash_Mirrors()
    {
        var p = T01FirstOutputMatrix.Plan();
        var b = StoryOutputBundleMatrix.Plan("T01");
        var expected = T01FirstOutputMatrix.HashHex16(
            LegalPublishGateMatrix.BundleContractContent(b));
        p.BundlePlanHashHex.Should().Be(expected);
    }

    // ───────────────────────── Per-shot dispatch hash ─────────────────────

    [Fact(DisplayName = Ns + " | PerShotDispatchHashHex is 16 uppercase hex chars")]
    public void Shots_Hash_Shape()
    {
        var h = T01FirstOutputMatrix.Plan().PerShotDispatchHashHex;
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | PerShotDispatchHashHex deterministic across runs")]
    public void Shots_Hash_Deterministic()
        => T01FirstOutputMatrix.Plan().PerShotDispatchHashHex
            .Should().Be(T01FirstOutputMatrix.Plan().PerShotDispatchHashHex);

    [Fact(DisplayName = Ns + " | every step ContractHashHex is 16 uppercase hex")]
    public void Step_Hashes_Shape()
    {
        foreach (var s in T01FirstOutputMatrix.Plan().Steps)
        {
            s.ContractHashHex.Length.Should().Be(16);
            s.ContractHashHex.Should().MatchRegex("^[0-9A-F]{16}$");
        }
    }

    [Fact(DisplayName = Ns + " | every step ContractHashHex deterministic")]
    public void Step_Hashes_Deterministic()
    {
        var a = T01FirstOutputMatrix.Plan().Steps;
        var b = T01FirstOutputMatrix.Plan().Steps;
        for (int i = 0; i < a.Length; i++)
            a[i].ContractHashHex.Should().Be(b[i].ContractHashHex);
    }

    [Fact(DisplayName = Ns + " | 5 shot-step ContractHashHex values are distinct")]
    public void Shot_Hashes_Distinct()
    {
        var shotSteps = T01FirstOutputMatrix.Plan().Steps
            .Where(s => s.Kind == "shot").Select(s => s.ContractHashHex);
        shotSteps.Distinct().Count().Should().Be(5);
    }

    // ───────────────────────── Reason surface ────────────────────────────

    [Fact(DisplayName = Ns + " | Reason contains Ns + story + tier + allowed + steps + frames")]
    public void Reason_Surface()
    {
        var p = T01FirstOutputMatrix.Plan();
        p.Reason.Should().Contain(Ns).And.Contain("story=T01")
                 .And.Contain("tier=A").And.Contain("allowed=true")
                 .And.Contain("steps=7").And.Contain("frames=");
    }

    [Fact(DisplayName = Ns + " | gate-step Reason contains decision + allowed")]
    public void Gate_Step_Reason()
    {
        var s = T01FirstOutputMatrix.Plan().Steps[0];
        s.Reason.Should().Contain("step=gate").And.Contain("decision=PASS")
                 .And.Contain("allowed=true");
    }

    [Theory(DisplayName = Ns + " | shot-step Reason contains shot key + frames + out")]
    [InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
    public void Shot_Step_Reason(int idx)
    {
        var s = T01FirstOutputMatrix.Plan().Steps[idx];
        s.Reason.Should().Contain("step=shot").And.Contain("frames=").And.Contain("out=");
    }

    [Fact(DisplayName = Ns + " | mux-step Reason contains final + frames")]
    public void Mux_Step_Reason()
    {
        var s = T01FirstOutputMatrix.Plan().Steps[^1];
        s.Reason.Should().Contain("step=mux")
                 .And.Contain("final=outputs/T01/final.mp4")
                 .And.Contain("frames=");
    }

    // ───────────────────────── Content / hash helpers ────────────────────

    [Fact(DisplayName = Ns + " | GatePrecheckContent contains P2.9 Ns + key fields")]
    public void Gate_Content_Surface()
    {
        var gate = LegalPublishGateMatrix.Plan("T01");
        var s    = T01FirstOutputMatrix.GatePrecheckContent(gate);
        s.Should().Contain(LegalPublishGateMatrix.Ns);
        s.Should().Contain("story=T01");
        s.Should().Contain("decision=PASS");
        s.Should().Contain("allowed=true");
    }

    [Fact(DisplayName = Ns + " | GatePrecheckContent(null) throws")]
    public void Gate_Content_Null_Throws()
    {
        Action act = () => T01FirstOutputMatrix.GatePrecheckContent(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | PerShotContent contains P2.7 Ns + shot fields")]
    public void Shot_Content_Surface()
    {
        var shot = BlenderShotDispatchMatrix.Plan("T01", 0);
        var s    = T01FirstOutputMatrix.PerShotContent(shot);
        s.Should().Contain(BlenderShotDispatchMatrix.Ns);
        s.Should().Contain("shot=T01-shot-00");
        s.Should().Contain("fps=30");
        s.Should().Contain("argv=");
    }

    [Fact(DisplayName = Ns + " | PerShotContent(null) throws")]
    public void Shot_Content_Null_Throws()
    {
        Action act = () => T01FirstOutputMatrix.PerShotContent(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | PerShotDispatchContent default array throws")]
    public void Shots_Content_Default_Throws()
    {
        Action act = () => T01FirstOutputMatrix.PerShotDispatchContent(
            default(System.Collections.Immutable.ImmutableArray<BlenderShotDispatchPlan>));
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | HashHex16 is 16 uppercase hex chars")]
    public void HashHex16_Shape()
    {
        var h = T01FirstOutputMatrix.HashHex16("hello");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | HashHex16 deterministic")]
    public void HashHex16_Deterministic()
        => T01FirstOutputMatrix.HashHex16("payload")
            .Should().Be(T01FirstOutputMatrix.HashHex16("payload"));

    [Fact(DisplayName = Ns + " | HashHex16 distinguishes inputs")]
    public void HashHex16_Different()
        => T01FirstOutputMatrix.HashHex16("a")
            .Should().NotBe(T01FirstOutputMatrix.HashHex16("b"));

    [Fact(DisplayName = Ns + " | HashHex16(null) throws")]
    public void HashHex16_Null_Throws()
    {
        Action act = () => T01FirstOutputMatrix.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Signed receipt ────────────────────────────

    [Fact(DisplayName = Ns + " | signer Ns pinned")]
    public void Signer_Ns_Pinned()
        => T01FirstOutputManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | schema tag pinned to v1")]
    public void Schema_Pinned()
        => T01FirstOutputManifestReceipt.SchemaTag
            .Should().Be("cinema.t01-first-output.manifest.v1");

    [Fact(DisplayName = Ns + " | sign + verify round-trip succeeds")]
    public void Sign_Verify_RoundTrip()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        T01FirstOutputManifestReceiptSigner.Verify(s, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tamper on GatePrecheckHashHex fails verify")]
    public void Tamper_Gate_Fails()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { GatePrecheckHashHex = "DEADBEEFDEADBEEF" };
        T01FirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on PerShotDispatchHashHex fails verify")]
    public void Tamper_Shots_Fails()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { PerShotDispatchHashHex = "FEEDFACEFEEDFACE" };
        T01FirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on BundlePlanHashHex fails verify")]
    public void Tamper_Bundle_Fails()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { BundlePlanHashHex = "0000000000000000" };
        T01FirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on GatePublishAllowed fails verify")]
    public void Tamper_Allowed_Fails()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { GatePublishAllowed = false };
        T01FirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on PerShotCount fails verify")]
    public void Tamper_ShotCount_Fails()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { PerShotCount = 99 };
        T01FirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on ExpectedTotalFrames fails verify")]
    public void Tamper_Frames_Fails()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { ExpectedTotalFrames = 9999 };
        T01FirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on ExecutionOrderCanonical fails verify")]
    public void Tamper_ExecOrder_Fails()
    {
        var s = T01FirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { ExecutionOrderCanonical = "tampered" };
        T01FirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Verify(null) returns false")]
    public void Verify_Null_False()
        => T01FirstOutputManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Verify with empty sig returns false")]
    public void Verify_Empty_Sig_False()
    {
        var r = DraftReceipt() with { ContentHashBlake2b = "abc", SignatureHex = "" };
        T01FirstOutputManifestReceiptSigner.Verify(r, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Sign(null) throws")]
    public void Sign_Null_Throws()
    {
        Action act = () => T01FirstOutputManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | CanonicalJson deterministic")]
    public void Canonical_Json_Deterministic()
    {
        var r = DraftReceipt();
        T01FirstOutputManifestReceiptSigner.CanonicalJson(r)
            .Should().Equal(T01FirstOutputManifestReceiptSigner.CanonicalJson(r));
    }

    [Fact(DisplayName = Ns + " | CanonicalJson differs when ExecutionOrderCanonical differs")]
    public void Canonical_Json_Differs()
    {
        var a = T01FirstOutputManifestReceiptSigner.CanonicalJson(DraftReceipt());
        var b = T01FirstOutputManifestReceiptSigner.CanonicalJson(
            DraftReceipt() with { ExecutionOrderCanonical = "different" });
        a.Should().NotEqual(b);
    }

    [Fact(DisplayName = Ns + " | signer HashHex16 returns 16 uppercase hex")]
    public void Signer_HashHex16_Shape()
    {
        var h = T01FirstOutputManifestReceiptSigner.HashHex16("argv");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | signer HashHex16(null) throws")]
    public void Signer_HashHex16_Null_Throws()
    {
        Action act = () => T01FirstOutputManifestReceiptSigner.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Runbook lint ──────────────────────────────

    [Fact(DisplayName = Ns + " | T01_FIRST_OUTPUT_RUNBOOK.md exists + lints surface")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "T01_FIRST_OUTPUT_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing|" + path);
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.t01-first-output.manifest.v1");
        text.Should().Contain("P2.7");
        text.Should().Contain("P2.8");
        text.Should().Contain("P2.9");
        text.Should().Contain("RUN_REAL_T01");
        text.Should().Contain("BCP_BLENDER_EXE");
        text.Should().Contain("BCP_FFMPEG_EXE");
        text.Should().Contain("brother proceed p2.10 t01 first done");
        text.Should().Contain("brother lock p2.10 t01 first done");
    }

    [Fact(DisplayName = Ns + " | runbook honest deferrals (Vow-12) listed")]
    public void Runbook_Honest_Deferrals()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "runbooks", "T01_FIRST_OUTPUT_RUNBOOK.md"));
        text.Should().Contain("Vow-12");
        text.Should().Contain("bytes-hash NOT charter-pinned");
        text.Should().Contain("No per-shot retry");
        text.Should().Contain("No parallel rendering");
    }

    // ───────────────────────── Helpers ───────────────────────────────────

    private static T01FirstOutputManifestReceipt DraftReceipt()
    {
        var p = T01FirstOutputMatrix.Plan();
        return new T01FirstOutputManifestReceipt(
            Schema:                     T01FirstOutputManifestReceipt.SchemaTag,
            StoryId:                    p.StoryId,
            Tier:                       p.Tier,
            GatePrecheckHashHex:        p.GatePrecheckHashHex,
            GatePublishAllowed:         p.GatePublishAllowed,
            PerShotDispatchHashHex:     p.PerShotDispatchHashHex,
            PerShotCount:               p.PerShotDispatchPlans.Length,
            BundlePlanHashHex:          p.BundlePlanHashHex,
            ExpectedFinalOutputRelPath: p.ExpectedFinalOutputRelPath,
            ExpectedTotalFrames:        p.ExpectedTotalFrames,
            ExpectedTotalDurationSec:   p.ExpectedTotalDurationSec,
            OrchestrationStepCount:     p.OrchestrationStepCount,
            ExecutionOrderCanonical:    p.ExecutionOrderCanonical,
            GeneratedAtUtcIso:          "2026-05-04T12:00:00Z",
            OperatorId:                 "bcp-test",
            ContentHashBlake2b:         "",
            SignatureHex:               "");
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
