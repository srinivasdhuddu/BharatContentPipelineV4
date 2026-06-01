// P2.12 — Tests for Phase2AcceptanceMatrix + Phase2AcceptanceManifestReceipt.
// Reason-trace Ns: cinema.phase2.acceptance.
// Vow-11 charter eligible (no Live half).

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.FirstOutput;
using SharedLibrary.PhaseAcceptance;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.PhaseAcceptance;

[Trait("Phase", "Phase2-P2.12-PhaseAcceptance")]
public sealed class Phase2AcceptanceMatrixTests
{
    public const string Ns = "cinema.phase2.acceptance";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Constants ──────────────────────────────────

    [Fact(DisplayName = Ns + " | Ns pinned")]
    public void Ns_Pinned()
        => Phase2AcceptanceMatrix.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | CanonicalSubPhaseCount = 11")]
    public void Count_11()
        => Phase2AcceptanceMatrix.CanonicalSubPhaseCount.Should().Be(11);

    [Fact(DisplayName = Ns + " | ParentTriggerVerbatim exact")]
    public void Parent_Trigger()
        => Phase2AcceptanceMatrix.ParentTriggerVerbatim
            .Should().Be("brother lock phase 2 cinema first done");

    [Fact(DisplayName = Ns + " | signer Ns pinned")]
    public void Signer_Ns()
        => Phase2AcceptanceManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | schema tag v1 pinned")]
    public void Schema_Tag()
        => Phase2AcceptanceManifestReceipt.SchemaTag
            .Should().Be("cinema.phase-2.acceptance.v1");

    // ───────────────────────── Plan shape ────────────────────────────────

    [Fact(DisplayName = Ns + " | Plan() non-null + 11 rows")]
    public void Plan_Shape()
    {
        var p = Phase2AcceptanceMatrix.Plan();
        p.Should().NotBeNull();
        p.SubPhaseCount.Should().Be(11);
        p.SubPhases.Length.Should().Be(11);
    }

    [Fact(DisplayName = Ns + " | rows have ascending Index 1..11")]
    public void Rows_Indexed()
    {
        var idx = Phase2AcceptanceMatrix.Plan().SubPhases.Select(r => r.Index).ToArray();
        idx.Should().Equal(Enumerable.Range(1, 11).ToArray());
    }

    [Theory(DisplayName = Ns + " | each row pins (Tag, Ns, SchemaTag) canonical")]
    [InlineData( 1, "P2.1",  "cinema.phase2.render-budget",                "cinema.render-budget.attestation.v1")]
    [InlineData( 2, "P2.2",  "cinema.phase2.script-gen",                   "cinema.script.manifest.v1")]
    [InlineData( 3, "P2.3",  "cinema.phase2.storyboard",                   "cinema.storyboard.manifest.v1")]
    [InlineData( 4, "P2.4",  "cinema.phase2.telugu-voice",                 "cinema.voice-track.manifest.v1")]
    [InlineData( 5, "P2.5",  "cinema.phase2.motif-binding",                "cinema.motif-binding.manifest.v1")]
    [InlineData( 6, "P2.6",  "cinema.phase2.krishna-rig",                  "cinema.krishna-rig.manifest.v1")]
    [InlineData( 7, "P2.7",  "cinema.phase2.render-dispatch",              "cinema.render-dispatch.manifest.v1")]
    [InlineData( 8, "P2.8",  "cinema.phase2.story-bundle",                 "cinema.story-bundle.manifest.v1")]
    [InlineData( 9, "P2.9",  "cinema.phase2.legal-gate",                   "cinema.legal-publish-gate.manifest.v1")]
    [InlineData(10, "P2.10", "cinema.phase2.t01-first-output",             "cinema.t01-first-output.manifest.v1")]
    [InlineData(11, "P2.11", "cinema.phase2.all-stories-first-output",     "cinema.all-stories-first-output.manifest.v1")]
    public void Row_Pin(int index, string tag, string ns, string schema)
    {
        var row = Phase2AcceptanceMatrix.Plan().SubPhases[index - 1];
        row.Index.Should().Be(index);
        row.Tag.Should().Be(tag);
        row.Ns.Should().Be(ns);
        row.SchemaTag.Should().Be(schema);
        row.ContractHashHex.Length.Should().Be(16);
        row.ContractHashHex.Should().MatchRegex("^[0-9A-F]{16}$");
    }

    [Fact(DisplayName = Ns + " | P2.11 row reuses live AllStoriesFirstOutputMatrix.PlanAll().AggregateOrchestrationHashHex")]
    public void P211_Row_Binds_Live()
    {
        var live = AllStoriesFirstOutputMatrix.PlanAll().AggregateOrchestrationHashHex;
        var p    = Phase2AcceptanceMatrix.Plan();
        p.P11AggregateHashHex.Should().Be(live);
        p.SubPhases.Single(r => r.Tag == "P2.11").ContractHashHex.Should().Be(live);
    }

    [Fact(DisplayName = Ns + " | SubPhaseRowsCanonical = 'P2.1=h|P2.2=h|...|P2.11=h'")]
    public void Canon_Format()
    {
        var p     = Phase2AcceptanceMatrix.Plan();
        var parts = p.SubPhaseRowsCanonical.Split('|');
        parts.Length.Should().Be(11);
        for (int i = 0; i < 11; i++)
        {
            var kv = parts[i].Split('=');
            kv.Length.Should().Be(2);
            kv[0].Should().Be(p.SubPhases[i].Tag);
            kv[1].Should().Be(p.SubPhases[i].ContractHashHex);
        }
    }

    [Fact(DisplayName = Ns + " | AllSubPhasesAccepted = true at ship")]
    public void All_Accepted_True()
        => Phase2AcceptanceMatrix.Plan().AllSubPhasesAccepted.Should().BeTrue();

    [Fact(DisplayName = Ns + " | ExpectedTotal* matches live AllStoriesFirstOutputMatrix.PlanAll()")]
    public void Totals_Match_Live()
    {
        var p11 = AllStoriesFirstOutputMatrix.PlanAll();
        var p   = Phase2AcceptanceMatrix.Plan();
        p.ExpectedTotalShots      .Should().Be(p11.TotalShots);
        p.ExpectedTotalFrames     .Should().Be(p11.TotalFrames);
        p.ExpectedTotalDurationSec.Should().BeApproximately(p11.TotalDurationSec, 1e-9);
    }

    [Fact(DisplayName = Ns + " | AcceptanceHashHex is 16 uppercase hex + deterministic")]
    public void Acceptance_Hash_Shape()
    {
        var a = Phase2AcceptanceMatrix.Plan().AcceptanceHashHex;
        var b = Phase2AcceptanceMatrix.Plan().AcceptanceHashHex;
        a.Length.Should().Be(16);
        a.Should().MatchRegex("^[0-9A-F]{16}$");
        a.Should().Be(b);
    }

    [Fact(DisplayName = Ns + " | Reason surface contains Ns + seal + parent trigger")]
    public void Reason_Surface()
    {
        var p = Phase2AcceptanceMatrix.Plan();
        p.Reason.Should().Contain(Ns);
        p.Reason.Should().Contain("subphases=11");
        p.Reason.Should().Contain("allAccepted=true");
        p.Reason.Should().Contain("seal=" + p.AcceptanceHashHex);
        p.Reason.Should().Contain("parent=" + Phase2AcceptanceMatrix.ParentTriggerVerbatim);
    }

    [Fact(DisplayName = Ns + " | ParentTrigger field surfaces verbatim")]
    public void Plan_Parent_Trigger()
        => Phase2AcceptanceMatrix.Plan().ParentTrigger
            .Should().Be("brother lock phase 2 cinema first done");

    [Fact(DisplayName = Ns + " | HashHex16 shape + null guard")]
    public void HashHex16()
    {
        var h = Phase2AcceptanceMatrix.HashHex16("payload");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
        Action act = () => Phase2AcceptanceMatrix.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Signed receipt ────────────────────────────

    [Fact(DisplayName = Ns + " | sign + verify round-trip succeeds")]
    public void Sign_Verify_RoundTrip()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        Phase2AcceptanceManifestReceiptSigner.Verify(s, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tamper on SubPhaseCount fails verify")]
    public void Tamper_SubPhaseCount()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { SubPhaseCount = 10 };
        Phase2AcceptanceManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on SubPhaseRowsCanonical fails verify")]
    public void Tamper_Canon()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { SubPhaseRowsCanonical = "tampered" };
        Phase2AcceptanceManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on P11AggregateHashHex fails verify")]
    public void Tamper_P11()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { P11AggregateHashHex = "DEADBEEFDEADBEEF" };
        Phase2AcceptanceManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on AcceptanceHashHex fails verify")]
    public void Tamper_Acceptance()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { AcceptanceHashHex = "DEADBEEFDEADBEEF" };
        Phase2AcceptanceManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on AllSubPhasesAccepted fails verify")]
    public void Tamper_AllAccepted()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { AllSubPhasesAccepted = false };
        Phase2AcceptanceManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on ParentTrigger fails verify")]
    public void Tamper_Parent()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { ParentTrigger = "brother lock phase 2 different" };
        Phase2AcceptanceManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on ExpectedTotalShots fails verify")]
    public void Tamper_Shots()
    {
        var s = Phase2AcceptanceManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { ExpectedTotalShots = 9999 };
        Phase2AcceptanceManifestReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Verify(null) returns false")]
    public void Verify_Null()
        => Phase2AcceptanceManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Verify with empty SignatureHex returns false")]
    public void Verify_Empty_Sig()
    {
        var r = DraftReceipt() with { ContentHashBlake2b = "abc", SignatureHex = "" };
        Phase2AcceptanceManifestReceiptSigner.Verify(r, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Verify with empty ContentHashBlake2b returns false")]
    public void Verify_Empty_Hash()
    {
        var r = DraftReceipt() with { ContentHashBlake2b = "", SignatureHex = "abc" };
        Phase2AcceptanceManifestReceiptSigner.Verify(r, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Sign(null) throws")]
    public void Sign_Null_Throws()
    {
        Action act = () => Phase2AcceptanceManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | CanonicalJson deterministic")]
    public void Canon_Det()
    {
        var r = DraftReceipt();
        Phase2AcceptanceManifestReceiptSigner.CanonicalJson(r)
            .Should().Equal(Phase2AcceptanceManifestReceiptSigner.CanonicalJson(r));
    }

    [Fact(DisplayName = Ns + " | CanonicalJson differs on AcceptanceHashHex change")]
    public void Canon_Differs()
    {
        var a = Phase2AcceptanceManifestReceiptSigner.CanonicalJson(DraftReceipt());
        var b = Phase2AcceptanceManifestReceiptSigner.CanonicalJson(
            DraftReceipt() with { AcceptanceHashHex = "0000000000000000" });
        a.Should().NotEqual(b);
    }

    [Fact(DisplayName = Ns + " | signer HashHex16 shape + null guard")]
    public void Signer_HashHex16()
    {
        var h = Phase2AcceptanceManifestReceiptSigner.HashHex16("payload");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
        Action act = () => Phase2AcceptanceManifestReceiptSigner.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ───────────────────────── Runbook lint ──────────────────────────────

    [Fact(DisplayName = Ns + " | PHASE_2_ACCEPTANCE_RUNBOOK.md exists + surface lint")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
            "PHASE_2_ACCEPTANCE_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing|" + path);
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.phase-2.acceptance.v1");
        text.Should().Contain("brother proceed p2.12 phase 2 sealed");
        text.Should().Contain("brother lock p2.12 phase 2 sealed");
        text.Should().Contain("brother lock phase 2 cinema first done");
        text.Should().Contain("Vow-12");
    }

    // ───────────────────────── Helpers ───────────────────────────────────

    private static Phase2AcceptanceManifestReceipt DraftReceipt()
    {
        var p = Phase2AcceptanceMatrix.Plan();
        return new Phase2AcceptanceManifestReceipt(
            Schema:                   Phase2AcceptanceManifestReceipt.SchemaTag,
            SubPhaseCount:            p.SubPhaseCount,
            SubPhaseRowsCanonical:    p.SubPhaseRowsCanonical,
            P11AggregateHashHex:      p.P11AggregateHashHex,
            ExpectedTotalShots:       p.ExpectedTotalShots,
            ExpectedTotalFrames:      p.ExpectedTotalFrames,
            ExpectedTotalDurationSec: p.ExpectedTotalDurationSec,
            AllSubPhasesAccepted:     p.AllSubPhasesAccepted,
            AcceptanceHashHex:        p.AcceptanceHashHex,
            ParentTrigger:            p.ParentTrigger,
            GeneratedAtUtcIso:        "2026-05-04T12:00:00Z",
            OperatorId:               "bcp-test",
            ContentHashBlake2b:       "",
            SignatureHex:             "");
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
