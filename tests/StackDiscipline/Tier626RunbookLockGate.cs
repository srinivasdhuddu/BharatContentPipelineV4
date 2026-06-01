// Bharat Cinema OS · Tier 6.26 — CrossFilmRunbookSigner lock gate.
// Env: RUN_TIER6_26_RUNBOOK_LOCK=1
// Ns:  cinema.film.runbook.master

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Film.V1.Budget;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Fatigue;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using SharedLibrary.Intelligence.Film.V1.Runbook;
using Xunit;

namespace StackDiscipline.Tier626RunbookLockGate;

public sealed class Tier626RunbookLockGate
{
    private const string Ns = "cinema.film.runbook.master";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_26_RUNBOOK_LOCK") == "1";

    private static FilmDefinition Row(string id, int cost, string lane, string story, string p1, string p2) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId: id, title: $"Film {id}", nativityLaneTag: lane,
            protagonistName: $"Hero-{id}", storyCategoryTag: story,
            primaryFormatTag: p1, secondaryFormatTag: p2, renderTierTag: "T1080",
            renderCostCeilingInr: cost, targetRuntimeMinutes: 30,
            sequenceAnchors: new[] { "S1 Open" }, innovationsBound: new[] { $"i-{id}" });

    private sealed record Slate(
        FilmDefinitionRegistry Registry, FilmResonanceGraph Graph, ReleaseOrderPlan Plan,
        BudgetEnvelope Budget, AudienceFatigueProjection Fatigue);

    private static Slate FourFilmSlate()
    {
        var rows = new[] {
            Row("aa", 10000, "Telugu", "T1", "F1", "F2"),
            Row("bb", 20000, "Hindi",  "T2", "F3", "F4"),
            Row("cc",  5000, "Tamil",  "T3", "F5", "F6"),
            Row("dd", 40000, "Marathi","T4", "F7", "F8"),
        }.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg     = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
        var graph   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan    = ReleaseOrderPlanner.Plan(reg, graph, D, E, N);
        var budget  = BudgetEnvelopePlanner.Plan(reg, graph, plan, D, E, N);
        var fatigue = AudienceFatigueProjector.Project(reg, graph, plan, D, E, N);
        return new Slate(reg, graph, plan, budget, fatigue);
    }

    private static Slate AltSlate()
    {
        // Distinct catalogue → distinct hashes in every sub-receipt.
        var rows = new[] {
            Row("xx", 99000, "Bengali", "T9", "F11", "F12"),
            Row("yy", 99000, "Punjabi", "T9", "F13", "F14"),
        }.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg     = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
        var graph   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan    = ReleaseOrderPlanner.Plan(reg, graph, D, E, N);
        var budget  = BudgetEnvelopePlanner.Plan(reg, graph, plan, D, E, N);
        var fatigue = AudienceFatigueProjector.Project(reg, graph, plan, D, E, N);
        return new Slate(reg, graph, plan, budget, fatigue);
    }

    // ── ungated structural pins ─────────────────────────────────────
    [Fact] public void Ns_Pinned() => CrossFilmRunbookSigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Pinned() => CrossFilmRunbookReceipt.SchemaTag.Should().Be("cinema.film.runbook.master.v1");

    // ── happy paths ─────────────────────────────────────────────────
    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        CrossFilmRunbookSigner.Verify(r, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, E, N).Should().BeTrue();
    }
    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var a = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        var b = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        a.RunbookHashBlake2b.Should().Be(b.RunbookHashBlake2b);
        a.SignatureHex      .Should().Be(b.SignatureHex);
    }
    [Fact] public void Receipt_Carries_All_Five_Sub_Hashes()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        r.RegistryHashBlake2b          .Should().Be(s.Registry.RegistryHashBlake2b);
        r.GraphHashBlake2b             .Should().Be(s.Graph.GraphHashBlake2b);
        r.ReleasePlanHashBlake2b       .Should().Be(s.Plan.PlanHashBlake2b);
        r.BudgetEnvelopeHashBlake2b    .Should().Be(s.Budget.EnvelopeHashBlake2b);
        r.FatigueProjectionHashBlake2b .Should().Be(s.Fatigue.ProjectionHashBlake2b);
    }
    [Fact] public void Receipt_Summary_Mirrors_Budget_And_Fatigue()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        r.TotalBudgetInr           .Should().Be(s.Budget.TotalBudgetInr);
        r.MaxSingleSlotInr         .Should().Be(s.Budget.MaxSingleSlotInr);
        r.MaxFatiguePriorityOrdinal.Should().Be(s.Fatigue.MaxPriorityOrdinal);
        r.RegenTriggerCount        .Should().Be(s.Fatigue.RegenTriggerCount);
        r.FilmCount                .Should().Be(s.Registry.EntryCount);
    }
    [Fact] public void Different_Catalogues_Yield_Different_Runbook_Hashes()
    {
        if (!Active) return;
        var s1 = FourFilmSlate(); var s2 = AltSlate();
        var r1 = CrossFilmRunbookSigner.Mint(s1.Registry, s1.Graph, s1.Plan, s1.Budget, s1.Fatigue, D, E, N);
        var r2 = CrossFilmRunbookSigner.Mint(s2.Registry, s2.Graph, s2.Plan, s2.Budget, s2.Fatigue, D, E, N);
        r1.RunbookHashBlake2b.Should().NotBe(r2.RunbookHashBlake2b);
    }

    // ── fail-closed gates (sub-receipt corruption at Mint) ──────────
    [Fact] public void Refuses_Unverified_Registry()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var bad = s.Registry with { RegistryHashBlake2b = new string('0', 64) };
        Action act = () => CrossFilmRunbookSigner.Mint(bad, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*registry-unverified*");
    }
    [Fact] public void Refuses_Unverified_Graph()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var bad = s.Graph with { GraphHashBlake2b = new string('0', 64) };
        Action act = () => CrossFilmRunbookSigner.Mint(s.Registry, bad, s.Plan, s.Budget, s.Fatigue, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*graph-unverified*");
    }
    [Fact] public void Refuses_Unverified_ReleasePlan()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var bad = s.Plan with { PlanHashBlake2b = new string('0', 64) };
        Action act = () => CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, bad, s.Budget, s.Fatigue, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*release-plan-unverified*");
    }
    [Fact] public void Refuses_Unverified_Budget()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var bad = s.Budget with { EnvelopeHashBlake2b = new string('0', 64) };
        Action act = () => CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, bad, s.Fatigue, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*budget-unverified*");
    }
    [Fact] public void Refuses_Unverified_Fatigue()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var bad = s.Fatigue with { ProjectionHashBlake2b = new string('0', 64) };
        Action act = () => CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*fatigue-unverified*");
    }

    // ── cross-slate swap refusals (forge: pair sub-receipts from DIFFERENT slates) ──
    [Fact] public void Refuses_Budget_From_Wrong_Slate()
    {
        if (!Active) return;
        var s1 = FourFilmSlate(); var s2 = AltSlate();
        Action act = () => CrossFilmRunbookSigner.Mint(s1.Registry, s1.Graph, s1.Plan, s2.Budget, s1.Fatigue, D, E, N);
        // s2.Budget verifies against s2 internally but fails the cross-slate
        // Verify call because the budget is bound to s2.Registry/Plan, not s1.
        act.Should().Throw<InvalidOperationException>();
    }
    [Fact] public void Refuses_Fatigue_From_Wrong_Slate()
    {
        if (!Active) return;
        var s1 = FourFilmSlate(); var s2 = AltSlate();
        Action act = () => CrossFilmRunbookSigner.Mint(s1.Registry, s1.Graph, s1.Plan, s1.Budget, s2.Fatigue, D, E, N);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── tamper detection (Verify) ───────────────────────────────────
    [Fact] public void Tampered_RunbookHash_Breaks_Verify()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        var forged = r with { RunbookHashBlake2b = new string('0', 64) };
        CrossFilmRunbookSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_FilmCount_Breaks_Verify()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        var forged = r with { FilmCount = r.FilmCount + 1 };
        CrossFilmRunbookSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_TotalBudget_Breaks_Verify()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        var forged = r with { TotalBudgetInr = r.TotalBudgetInr + 1 };
        CrossFilmRunbookSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_MaxFatiguePriority_Breaks_Verify()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        var forged = r with { MaxFatiguePriorityOrdinal = r.MaxFatiguePriorityOrdinal + 1 };
        CrossFilmRunbookSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_BudgetHash_Breaks_Verify()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        var forged = r with { BudgetEnvelopeHashBlake2b = new string('A', 64) };
        CrossFilmRunbookSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_FatigueHash_Breaks_Verify()
    {
        if (!Active) return;
        var s = FourFilmSlate();
        var r = CrossFilmRunbookSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, D, E, N);
        var forged = r with { FatigueProjectionHashBlake2b = new string('B', 64) };
        CrossFilmRunbookSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, E, N).Should().BeFalse();
    }
    [Fact] public void Verify_Refuses_Sub_Receipt_From_Other_Slate()
    {
        if (!Active) return;
        var s1 = FourFilmSlate(); var s2 = AltSlate();
        var r = CrossFilmRunbookSigner.Mint(s1.Registry, s1.Graph, s1.Plan, s1.Budget, s1.Fatigue, D, E, N);
        // Verify with budget swapped from another slate must fail.
        CrossFilmRunbookSigner.Verify(r, s1.Registry, s1.Graph, s1.Plan, s2.Budget, s1.Fatigue, E, N).Should().BeFalse();
    }
}
