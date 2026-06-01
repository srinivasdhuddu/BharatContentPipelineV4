// Bharat Cinema OS · Tier 6.27 — RunbookExportEnvelope lock gate.
// Env: RUN_TIER6_27_RUNBOOK_EXPORT_LOCK=1
// Ns:  cinema.film.runbook.export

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
using SharedLibrary.Intelligence.Film.V1.RunbookExport;
using Xunit;

namespace StackDiscipline.Tier627RunbookExportLockGate;

public sealed class Tier627RunbookExportLockGate
{
    private const string Ns = "cinema.film.runbook.export";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_27_RUNBOOK_EXPORT_LOCK") == "1";

    private static FilmDefinition Row(string id, int cost, string lane, string story, string p1, string p2) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId: id, title: $"Film {id}", nativityLaneTag: lane,
            protagonistName: $"Hero-{id}", storyCategoryTag: story,
            primaryFormatTag: p1, secondaryFormatTag: p2, renderTierTag: "T1080",
            renderCostCeilingInr: cost, targetRuntimeMinutes: 30,
            sequenceAnchors: new[] { "S1 Open" }, innovationsBound: new[] { $"i-{id}" });

    private sealed record Slate(
        FilmDefinitionRegistry Registry, FilmResonanceGraph Graph, ReleaseOrderPlan Plan,
        BudgetEnvelope Budget, AudienceFatigueProjection Fatigue, CrossFilmRunbookReceipt Runbook);

    private static Slate BuildSlate(params FilmDefinition[] rows)
    {
        var sorted  = rows.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg     = FilmDefinitionRegistrySigner.Mint(sorted, D, E, N);
        var graph   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan    = ReleaseOrderPlanner.Plan(reg, graph, D, E, N);
        var budget  = BudgetEnvelopePlanner.Plan(reg, graph, plan, D, E, N);
        var fatigue = AudienceFatigueProjector.Project(reg, graph, plan, D, E, N);
        var runbook = CrossFilmRunbookSigner.Mint(reg, graph, plan, budget, fatigue, D, E, N);
        return new Slate(reg, graph, plan, budget, fatigue, runbook);
    }

    private static Slate ThreeFilmSlate() => BuildSlate(
        Row("aa", 10000, "Telugu", "T1", "F1", "F2"),
        Row("bb", 20000, "Hindi",  "T2", "F3", "F4"),
        Row("cc",  5000, "Tamil",  "T3", "F5", "F6"));

    private static Slate AltSlate() => BuildSlate(
        Row("xx", 99000, "Bengali", "T9", "F11", "F12"),
        Row("yy", 99000, "Punjabi", "T9", "F13", "F14"));

    // ── ungated structural pins ─────────────────────────────────────
    [Fact] public void Ns_Pinned() => RunbookExportSigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Pinned() =>
        RunbookExportEnvelope.SchemaTag.Should().Be("cinema.film.runbook.export.envelope.v1");

    // ── happy paths ─────────────────────────────────────────────────
    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var env = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        RunbookExportSigner.Verify(env, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, E, N).Should().BeTrue();
    }
    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var a = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        var b = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        a.EnvelopeHashBlake2b.Should().Be(b.EnvelopeHashBlake2b);
        a.SignatureHex       .Should().Be(b.SignatureHex);
    }
    [Fact] public void Envelope_Carries_All_Six_Sub_Hashes()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var env = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        env.RegistryHashBlake2b          .Should().Be(s.Registry.RegistryHashBlake2b);
        env.GraphHashBlake2b             .Should().Be(s.Graph.GraphHashBlake2b);
        env.ReleasePlanHashBlake2b       .Should().Be(s.Plan.PlanHashBlake2b);
        env.BudgetEnvelopeHashBlake2b    .Should().Be(s.Budget.EnvelopeHashBlake2b);
        env.FatigueProjectionHashBlake2b .Should().Be(s.Fatigue.ProjectionHashBlake2b);
        env.RunbookHashBlake2b           .Should().Be(s.Runbook.RunbookHashBlake2b);
    }
    [Fact] public void Different_Slates_Yield_Different_Envelopes()
    {
        if (!Active) return;
        var s1 = ThreeFilmSlate(); var s2 = AltSlate();
        var e1 = RunbookExportSigner.Mint(s1.Registry, s1.Graph, s1.Plan, s1.Budget, s1.Fatigue, s1.Runbook, D, E, N);
        var e2 = RunbookExportSigner.Mint(s2.Registry, s2.Graph, s2.Plan, s2.Budget, s2.Fatigue, s2.Runbook, D, E, N);
        e1.EnvelopeHashBlake2b.Should().NotBe(e2.EnvelopeHashBlake2b);
    }

    // ── fail-closed ─────────────────────────────────────────────────
    [Fact] public void Refuses_Unverified_Runbook_Chain()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var bad = s.Runbook with { RunbookHashBlake2b = new string('0', 64) };
        Action act = () => RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*runbook-chain-unverified*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_PayloadConcatHash_Breaks_Verify()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var env = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        var forged = env with { PayloadConcatHashBlake2b = new string('A', 64) };
        RunbookExportSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_EnvelopeHash_Breaks_Verify()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var env = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        var forged = env with { EnvelopeHashBlake2b = new string('0', 64) };
        RunbookExportSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_FilmCount_Breaks_Verify()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var env = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        var forged = env with { FilmCount = env.FilmCount + 1 };
        RunbookExportSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_RunbookHashField_Breaks_Verify()
    {
        if (!Active) return;
        var s = ThreeFilmSlate();
        var env = RunbookExportSigner.Mint(s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, D, E, N);
        var forged = env with { RunbookHashBlake2b = new string('F', 64) };
        RunbookExportSigner.Verify(forged, s.Registry, s.Graph, s.Plan, s.Budget, s.Fatigue, s.Runbook, E, N).Should().BeFalse();
    }
    [Fact] public void Cross_Slate_Sub_Receipt_Swap_Breaks_Verify()
    {
        if (!Active) return;
        var s1 = ThreeFilmSlate(); var s2 = AltSlate();
        var env = RunbookExportSigner.Mint(s1.Registry, s1.Graph, s1.Plan, s1.Budget, s1.Fatigue, s1.Runbook, D, E, N);
        // Replace budget at Verify-time with budget from a different slate.
        RunbookExportSigner.Verify(env, s1.Registry, s1.Graph, s1.Plan, s2.Budget, s1.Fatigue, s1.Runbook, E, N).Should().BeFalse();
    }
    [Fact] public void Cross_Slate_Runbook_Swap_Breaks_Verify()
    {
        if (!Active) return;
        var s1 = ThreeFilmSlate(); var s2 = AltSlate();
        var env = RunbookExportSigner.Mint(s1.Registry, s1.Graph, s1.Plan, s1.Budget, s1.Fatigue, s1.Runbook, D, E, N);
        RunbookExportSigner.Verify(env, s1.Registry, s1.Graph, s1.Plan, s1.Budget, s1.Fatigue, s2.Runbook, E, N).Should().BeFalse();
    }
}
