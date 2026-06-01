// P2.11 — Tests for StoryFirstOutputMatrix +
// AllStoriesFirstOutputMatrix + AllStoriesFirstOutputManifestReceipt.
// Reason-trace Ns: cinema.phase2.all-stories-first-output.
// Vow-11 charter eligible.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.FirstOutput;
using SharedLibrary.Receipts;
using SharedLibrary.Storyboard;
using Xunit;

namespace IntegrationTests.AllStoriesFirstOutput;

[Trait("Phase", "Phase2-P2.11-AllStoriesFirstOutput")]
public sealed class AllStoriesFirstOutputMatrixTests
{
    public const string StoryNs = "cinema.phase2.story-first-output";
    public const string AggNs   = "cinema.phase2.all-stories-first-output";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Constants ──────────────────────────────────

    [Fact(DisplayName = StoryNs + " | Ns pinned")]
    public void Story_Ns_Pinned()
        => StoryFirstOutputMatrix.Ns.Should().Be(StoryNs);

    [Fact(DisplayName = AggNs + " | Ns pinned")]
    public void Agg_Ns_Pinned()
        => AllStoriesFirstOutputMatrix.Ns.Should().Be(AggNs);

    [Fact(DisplayName = AggNs + " | CanonicalStoryCount = 13")]
    public void Canonical_Count_13()
        => AllStoriesFirstOutputMatrix.CanonicalStoryCount.Should().Be(13);

    [Fact(DisplayName = StoryNs + " | step kind constants mirror P2.10")]
    public void Step_Kinds_Mirror()
    {
        StoryFirstOutputMatrix.StepKindGate.Should().Be("gate");
        StoryFirstOutputMatrix.StepKindShot.Should().Be("shot");
        StoryFirstOutputMatrix.StepKindMux .Should().Be("mux");
    }

    // ───────────────────────── Per-story plan ────────────────────────────

    [Theory(DisplayName = StoryNs + " | Plan(storyId) non-null for all 13")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void Plan_All_13_NonNull(string s)
    {
        var p = StoryFirstOutputMatrix.Plan(s);
        p.Should().NotBeNull();
        p.StoryId.Should().Be(s);
    }

    [Fact(DisplayName = StoryNs + " | Plan(null) throws")]
    public void Plan_Null_Throws()
    {
        Action act = () => StoryFirstOutputMatrix.Plan(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory(DisplayName = StoryNs + " | step count = 1 gate + N shots + 1 mux")]
    [InlineData("T01", 5  + 2)]
    [InlineData("T02", 5  + 2)]
    [InlineData("T03", 5  + 2)]
    [InlineData("T04", 8  + 2)]
    [InlineData("T05", 10 + 2)]
    [InlineData("T06", 8  + 2)]
    [InlineData("T07", 5  + 2)]
    [InlineData("T08", 5  + 2)]
    [InlineData("T09", 5  + 2)]
    [InlineData("T10", 5  + 2)]
    [InlineData("T11", 5  + 2)]
    [InlineData("T12", 5  + 2)]
    [InlineData("T13", 5  + 2)]
    public void Step_Counts_Pinned(string s, int expected)
        => StoryFirstOutputMatrix.Plan(s).OrchestrationStepCount.Should().Be(expected);

    [Theory(DisplayName = StoryNs + " | Steps.Length = OrchestrationStepCount")]
    [InlineData("T01")][InlineData("T05")][InlineData("T07")][InlineData("T13")]
    public void Steps_Length_Matches(string s)
    {
        var p = StoryFirstOutputMatrix.Plan(s);
        p.Steps.Length.Should().Be(p.OrchestrationStepCount);
    }

    [Theory(DisplayName = StoryNs + " | step 1 is gate with storyId key")]
    [InlineData("T02")][InlineData("T05")][InlineData("T13")]
    public void Step1_Gate(string s)
    {
        var st = StoryFirstOutputMatrix.Plan(s).Steps[0];
        st.Ordinal.Should().Be(1);
        st.Kind.Should().Be("gate");
        st.Key.Should().Be(s);
    }

    [Theory(DisplayName = StoryNs + " | last step is mux with '<story>-mux' key")]
    [InlineData("T02")][InlineData("T05")][InlineData("T13")]
    public void Last_Step_Mux(string s)
    {
        var p  = StoryFirstOutputMatrix.Plan(s);
        var st = p.Steps[^1];
        st.Kind.Should().Be("mux");
        st.Key.Should().Be(s + "-mux");
        st.Ordinal.Should().Be(p.OrchestrationStepCount);
    }

    [Theory(DisplayName = StoryNs + " | step ordinals strictly ascending 1..N")]
    [InlineData("T01")][InlineData("T04")][InlineData("T05")][InlineData("T07")]
    public void Step_Ordinals_Ascending(string s)
    {
        var p = StoryFirstOutputMatrix.Plan(s);
        var ords = p.Steps.Select(x => x.Ordinal).ToArray();
        ords.Should().BeInAscendingOrder();
        ords[0].Should().Be(1);
        ords[^1].Should().Be(p.OrchestrationStepCount);
    }

    [Theory(DisplayName = StoryNs + " | ExecutionOrderCanonical starts with gate, ends with mux")]
    [InlineData("T01")][InlineData("T05")][InlineData("T13")]
    public void Exec_Order_Bookends(string s)
    {
        var eo = StoryFirstOutputMatrix.Plan(s).ExecutionOrderCanonical;
        eo.Should().StartWith("gate:" + s + "|");
        eo.Should().EndWith("|mux:" + s + "-mux");
    }

    [Theory(DisplayName = StoryNs + " | GatePublishAllowed = true (13/13 PASS today)")]
    [InlineData("T01")][InlineData("T02")][InlineData("T03")]
    [InlineData("T04")][InlineData("T05")][InlineData("T06")]
    [InlineData("T07")][InlineData("T08")][InlineData("T09")]
    [InlineData("T10")][InlineData("T11")][InlineData("T12")][InlineData("T13")]
    public void All_Gates_Allow(string s)
        => StoryFirstOutputMatrix.Plan(s).GatePublishAllowed.Should().BeTrue();

    [Theory(DisplayName = StoryNs + " | OrchestrationHashHex is 16 uppercase hex + deterministic")]
    [InlineData("T01")][InlineData("T05")][InlineData("T13")]
    public void Orch_Hash_Shape(string s)
    {
        var a = StoryFirstOutputMatrix.Plan(s).OrchestrationHashHex;
        var b = StoryFirstOutputMatrix.Plan(s).OrchestrationHashHex;
        a.Length.Should().Be(16);
        a.Should().MatchRegex("^[0-9A-F]{16}$");
        a.Should().Be(b);
    }

    [Fact(DisplayName = StoryNs + " | 13 OrchestrationHashHex values are distinct")]
    public void Orch_Hashes_Distinct()
    {
        var hashes = StoryboardShotMatrix.CanonicalStoryIds
            .Select(s => StoryFirstOutputMatrix.Plan(s).OrchestrationHashHex)
            .ToArray();
        hashes.Distinct().Count().Should().Be(13);
    }

    [Theory(DisplayName = StoryNs + " | Reason surface contains Ns + story + steps + allowed + orch")]
    [InlineData("T01")][InlineData("T05")][InlineData("T13")]
    public void Reason_Surface(string s)
    {
        var p = StoryFirstOutputMatrix.Plan(s);
        p.Reason.Should().Contain(StoryNs)
                 .And.Contain("story=" + s)
                 .And.Contain("steps=" + p.OrchestrationStepCount)
                 .And.Contain("allowed=true")
                 .And.Contain("orch=" + p.OrchestrationHashHex);
    }

    // ───────────────────────── T01 equivalence pin ───────────────────────

    [Fact(DisplayName = StoryNs + " | T01 row matches P2.10 anchor — ExecutionOrderCanonical")]
    public void T01_Equivalence_ExecOrder()
        => StoryFirstOutputMatrix.Plan("T01").ExecutionOrderCanonical
            .Should().Be(T01FirstOutputMatrix.Plan().ExecutionOrderCanonical);

    [Fact(DisplayName = StoryNs + " | T01 row matches P2.10 anchor — GatePrecheckHashHex")]
    public void T01_Equivalence_GateHash()
        => StoryFirstOutputMatrix.Plan("T01").GatePrecheckHashHex
            .Should().Be(T01FirstOutputMatrix.Plan().GatePrecheckHashHex);

    [Fact(DisplayName = StoryNs + " | T01 row matches P2.10 anchor — PerShotDispatchHashHex")]
    public void T01_Equivalence_ShotsHash()
        => StoryFirstOutputMatrix.Plan("T01").PerShotDispatchHashHex
            .Should().Be(T01FirstOutputMatrix.Plan().PerShotDispatchHashHex);

    [Fact(DisplayName = StoryNs + " | T01 row matches P2.10 anchor — BundlePlanHashHex")]
    public void T01_Equivalence_BundleHash()
        => StoryFirstOutputMatrix.Plan("T01").BundlePlanHashHex
            .Should().Be(T01FirstOutputMatrix.Plan().BundlePlanHashHex);

    [Fact(DisplayName = StoryNs + " | T01 row matches P2.10 anchor — step contract hashes (order-aligned)")]
    public void T01_Equivalence_StepHashes()
    {
        var p11 = StoryFirstOutputMatrix.Plan("T01").Steps;
        var p10 = T01FirstOutputMatrix.Plan().Steps;
        p11.Length.Should().Be(p10.Length);
        for (int i = 0; i < p11.Length; i++)
        {
            p11[i].Kind           .Should().Be(p10[i].Kind);
            p11[i].Key            .Should().Be(p10[i].Key);
            p11[i].ContractHashHex.Should().Be(p10[i].ContractHashHex);
        }
    }

    // ───────────────────────── Aggregate plan ────────────────────────────

    [Fact(DisplayName = AggNs + " | PlanAll non-null + 13 stories")]
    public void PlanAll_13()
    {
        var p = AllStoriesFirstOutputMatrix.PlanAll();
        p.Should().NotBeNull();
        p.StoryCount.Should().Be(13);
        p.PerStoryPlans.Length.Should().Be(13);
    }

    [Fact(DisplayName = AggNs + " | PlanAll ordered Ordinal by StoryId")]
    public void PlanAll_Ordered()
    {
        var ids = AllStoriesFirstOutputMatrix.PlanAll()
            .PerStoryPlans.Select(p => p.StoryId).ToArray();
        ids.Should().Equal(StoryboardShotMatrix.CanonicalStoryIds);
    }

    [Fact(DisplayName = AggNs + " | AllGatesAllowPublish = true (13/13 PASS today)")]
    public void All_Allow_True()
        => AllStoriesFirstOutputMatrix.PlanAll().AllGatesAllowPublish.Should().BeTrue();

    [Fact(DisplayName = AggNs + " | AggregateOrchestrationHashHex is 16 uppercase hex + deterministic")]
    public void Agg_Hash_Shape()
    {
        var a = AllStoriesFirstOutputMatrix.PlanAll().AggregateOrchestrationHashHex;
        var b = AllStoriesFirstOutputMatrix.PlanAll().AggregateOrchestrationHashHex;
        a.Length.Should().Be(16);
        a.Should().MatchRegex("^[0-9A-F]{16}$");
        a.Should().Be(b);
    }

    [Fact(DisplayName = AggNs + " | PerStoryHashesCanonical contains all 13 story=hash pairs")]
    public void Canon_Contains_All()
    {
        var p = AllStoriesFirstOutputMatrix.PlanAll();
        foreach (var per in p.PerStoryPlans)
            p.PerStoryHashesCanonical.Should().Contain(per.StoryId + "=" + per.OrchestrationHashHex);
    }

    [Fact(DisplayName = AggNs + " | TotalShots = sum of per-story shot counts")]
    public void Total_Shots_Sum()
    {
        var p   = AllStoriesFirstOutputMatrix.PlanAll();
        int exp = p.PerStoryPlans.Sum(x => x.PerShotDispatchPlans.Length);
        p.TotalShots.Should().Be(exp);
    }

    [Fact(DisplayName = AggNs + " | TotalFrames = sum of per-story ExpectedTotalFrames")]
    public void Total_Frames_Sum()
    {
        var p   = AllStoriesFirstOutputMatrix.PlanAll();
        int exp = p.PerStoryPlans.Sum(x => x.ExpectedTotalFrames);
        p.TotalFrames.Should().Be(exp);
    }

    [Fact(DisplayName = AggNs + " | TotalDurationSec = sum of per-story durations")]
    public void Total_Dur_Sum()
    {
        var p      = AllStoriesFirstOutputMatrix.PlanAll();
        double exp = p.PerStoryPlans.Sum(x => x.ExpectedTotalDurationSec);
        p.TotalDurationSec.Should().BeApproximately(exp, 1e-9);
    }

    [Fact(DisplayName = AggNs + " | Reason surface contains Ns + counts + agg hash")]
    public void Agg_Reason_Surface()
    {
        var p = AllStoriesFirstOutputMatrix.PlanAll();
        p.Reason.Should().Contain(AggNs)
                 .And.Contain("stories=13")
                 .And.Contain("allowed=true")
                 .And.Contain("agg=" + p.AggregateOrchestrationHashHex);
    }

    // ───────────────────────── Signed receipt ────────────────────────────

    [Fact(DisplayName = AggNs + " | signer Ns pinned")]
    public void Signer_Ns_Pinned()
        => AllStoriesFirstOutputManifestReceiptSigner.Ns.Should().Be(AggNs);

    [Fact(DisplayName = AggNs + " | schema tag v1 pinned")]
    public void Schema_Pinned()
        => AllStoriesFirstOutputManifestReceipt.SchemaTag
            .Should().Be("cinema.all-stories-first-output.manifest.v1");

    [Fact(DisplayName = AggNs + " | sign + verify round-trip succeeds")]
    public void Sign_Verify_RoundTrip()
    {
        var s = AllStoriesFirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        AllStoriesFirstOutputManifestReceiptSigner.Verify(s, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = AggNs + " | tamper on StoryCount fails verify")]
    public void Tamper_StoryCount()
    {
        var s = AllStoriesFirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { StoryCount = 12 };
        AllStoriesFirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = AggNs + " | tamper on PerStoryHashesCanonical fails verify")]
    public void Tamper_Canon()
    {
        var s = AllStoriesFirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { PerStoryHashesCanonical = "tampered" };
        AllStoriesFirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = AggNs + " | tamper on AggregateOrchestrationHashHex fails verify")]
    public void Tamper_Agg_Hash()
    {
        var s = AllStoriesFirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { AggregateOrchestrationHashHex = "DEADBEEFDEADBEEF" };
        AllStoriesFirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = AggNs + " | tamper on TotalShots fails verify")]
    public void Tamper_Total_Shots()
    {
        var s = AllStoriesFirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { TotalShots = 999 };
        AllStoriesFirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = AggNs + " | tamper on TotalFrames fails verify")]
    public void Tamper_Total_Frames()
    {
        var s = AllStoriesFirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { TotalFrames = 999 };
        AllStoriesFirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = AggNs + " | tamper on AllGatesAllowPublish fails verify")]
    public void Tamper_Allowed()
    {
        var s = AllStoriesFirstOutputManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { AllGatesAllowPublish = false };
        AllStoriesFirstOutputManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = AggNs + " | Verify(null) returns false")]
    public void Verify_Null_False()
        => AllStoriesFirstOutputManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = AggNs + " | Verify with empty SignatureHex returns false")]
    public void Verify_Empty_Sig()
    {
        var r = DraftReceipt() with { ContentHashBlake2b = "abc", SignatureHex = "" };
        AllStoriesFirstOutputManifestReceiptSigner.Verify(r, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = AggNs + " | Sign(null) throws")]
    public void Sign_Null_Throws()
    {
        Action act = () => AllStoriesFirstOutputManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = AggNs + " | CanonicalJson deterministic")]
    public void Canon_Json_Det()
    {
        var r = DraftReceipt();
        AllStoriesFirstOutputManifestReceiptSigner.CanonicalJson(r)
            .Should().Equal(AllStoriesFirstOutputManifestReceiptSigner.CanonicalJson(r));
    }

    [Fact(DisplayName = AggNs + " | CanonicalJson differs when AggregateOrchestrationHashHex differs")]
    public void Canon_Json_Differs()
    {
        var a = AllStoriesFirstOutputManifestReceiptSigner.CanonicalJson(DraftReceipt());
        var b = AllStoriesFirstOutputManifestReceiptSigner.CanonicalJson(
            DraftReceipt() with { AggregateOrchestrationHashHex = "0000000000000000" });
        a.Should().NotEqual(b);
    }

    [Fact(DisplayName = AggNs + " | signer HashHex16 shape + null guard")]
    public void Signer_HashHex16()
    {
        var h = AllStoriesFirstOutputManifestReceiptSigner.HashHex16("payload");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
        Action act = () => AllStoriesFirstOutputManifestReceiptSigner.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Runbook lint ──────────────────────────────

    [Fact(DisplayName = AggNs + " | ALL_STORIES_FIRST_OUTPUT_RUNBOOK.md exists + surface lint")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
            "ALL_STORIES_FIRST_OUTPUT_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(AggNs + "|runbook-missing|" + path);
        var text = File.ReadAllText(path);
        text.Should().Contain(AggNs);
        text.Should().Contain(StoryNs);
        text.Should().Contain("cinema.all-stories-first-output.manifest.v1");
        text.Should().Contain("brother proceed p2.11 all 13 done");
        text.Should().Contain("brother lock p2.11 all 13 done");
        text.Should().Contain("Vow-12");
    }

    // ───────────────────────── Helpers ───────────────────────────────────

    private static AllStoriesFirstOutputManifestReceipt DraftReceipt()
    {
        var p = AllStoriesFirstOutputMatrix.PlanAll();
        return new AllStoriesFirstOutputManifestReceipt(
            Schema:                        AllStoriesFirstOutputManifestReceipt.SchemaTag,
            StoryCount:                    p.StoryCount,
            PerStoryHashesCanonical:       p.PerStoryHashesCanonical,
            AggregateOrchestrationHashHex: p.AggregateOrchestrationHashHex,
            TotalShots:                    p.TotalShots,
            TotalFrames:                   p.TotalFrames,
            TotalDurationSec:              p.TotalDurationSec,
            AllGatesAllowPublish:          p.AllGatesAllowPublish,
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
        if (dir is null) throw new InvalidOperationException(AggNs + "|repo-root-not-found");
        return dir.FullName;
    }
}
