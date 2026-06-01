// Bharat Cinema OS · Tier 6.28 — SlateRefreshDelta lock gate.
// Env: RUN_TIER6_28_SLATE_DELTA_LOCK=1
// Ns:  cinema.film.slate.refresh.delta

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
using SharedLibrary.Intelligence.Film.V1.SlateDelta;
using Xunit;

namespace StackDiscipline.Tier628SlateDeltaLockGate;

public sealed class Tier628SlateDeltaLockGate
{
    private const string Ns = "cinema.film.slate.refresh.delta";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_28_SLATE_DELTA_LOCK") == "1";

    private static FilmDefinition Row(string id) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId: id, title: $"Film {id}", nativityLaneTag: "Telugu",
            protagonistName: $"Hero-{id}", storyCategoryTag: "T1",
            primaryFormatTag: $"P-{id}", secondaryFormatTag: $"S-{id}",
            renderTierTag: "T1080", renderCostCeilingInr: 1000,
            targetRuntimeMinutes: 30,
            sequenceAnchors: new[] { "S1 Open" }, innovationsBound: new[] { $"i-{id}" });

    private static SlateBundle Slate(params string[] ids)
    {
        var rows    = ids.Select(Row).OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg     = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
        var graph   = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan    = ReleaseOrderPlanner.Plan(reg, graph, D, E, N);
        var budget  = BudgetEnvelopePlanner.Plan(reg, graph, plan, D, E, N);
        var fatigue = AudienceFatigueProjector.Project(reg, graph, plan, D, E, N);
        var runbook = CrossFilmRunbookSigner.Mint(reg, graph, plan, budget, fatigue, D, E, N);
        return new SlateBundle(reg, graph, plan, budget, fatigue, runbook);
    }

    // ── ungated structural pins ─────────────────────────────────────
    [Fact] public void Ns_Pinned() => SlateRefreshDeltaSigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Pinned() =>
        SlateRefreshDelta.SchemaTag.Should().Be("cinema.film.slate.refresh.delta.v1");

    // ── classification correctness ──────────────────────────────────
    [Fact] public void Added_Removed_Retained_Computed_Correctly()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb", "cc");        // {aa, bb, cc}
        var newS = Slate("bb", "cc", "dd", "ee");  // {bb, cc, dd, ee}
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        d.AddedFilmIds   .Should().Equal(new[] { "dd", "ee" });   // ordinal-asc
        d.RemovedFilmIds .Should().Equal(new[] { "aa" });
        d.RetainedFilmIds.Should().Equal(new[] { "bb", "cc" });
        d.OldFilmCount.Should().Be(3);
        d.NewFilmCount.Should().Be(4);
        d.NetGrowth   .Should().Be(1);
    }

    [Fact] public void Disjoint_Slates_Have_Empty_Retained()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb");
        var newS = Slate("xx", "yy");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        d.RetainedFilmIds.Should().BeEmpty();
        d.AddedFilmIds   .Should().Equal(new[] { "xx", "yy" });
        d.RemovedFilmIds .Should().Equal(new[] { "aa", "bb" });
        d.NetGrowth      .Should().Be(0);
    }

    [Fact] public void Pure_Growth_Has_Empty_Removed()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb");
        var newS = Slate("aa", "bb", "cc");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        d.RemovedFilmIds .Should().BeEmpty();
        d.AddedFilmIds   .Should().Equal(new[] { "cc" });
        d.RetainedFilmIds.Should().Equal(new[] { "aa", "bb" });
        d.NetGrowth      .Should().Be(1);
    }

    [Fact] public void Pure_Shrink_Has_Empty_Added_And_Negative_Growth()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb", "cc");
        var newS = Slate("aa", "bb");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        d.AddedFilmIds   .Should().BeEmpty();
        d.RemovedFilmIds .Should().Equal(new[] { "cc" });
        d.RetainedFilmIds.Should().Equal(new[] { "aa", "bb" });
        d.NetGrowth      .Should().Be(-1);
    }

    // ── round trip + determinism ────────────────────────────────────
    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        SlateRefreshDeltaSigner.Verify(d, oldS, newS, E, N).Should().BeTrue();
    }
    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var a = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        var b = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        a.DeltaHashBlake2b.Should().Be(b.DeltaHashBlake2b);
        a.SignatureHex    .Should().Be(b.SignatureHex);
    }
    [Fact] public void Bound_To_Both_Runbook_Hashes()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("bb", "cc");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        d.OldRunbookHashBlake2b.Should().Be(oldS.Runbook.RunbookHashBlake2b);
        d.NewRunbookHashBlake2b.Should().Be(newS.Runbook.RunbookHashBlake2b);
    }

    // ── fail-closed ─────────────────────────────────────────────────
    [Fact] public void Refuses_Identical_Runbooks()
    {
        if (!Active) return;
        var s = Slate("aa", "bb");
        Action act = () => SlateRefreshDeltaSigner.Mint(s, s, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*runbooks-identical*");
    }
    [Fact] public void Refuses_Unverified_Old_Runbook()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var bad = oldS with { Runbook = oldS.Runbook with { RunbookHashBlake2b = new string('0', 64) } };
        Action act = () => SlateRefreshDeltaSigner.Mint(bad, newS, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*old-runbook-unverified*");
    }
    [Fact] public void Refuses_Unverified_New_Runbook()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var bad = newS with { Runbook = newS.Runbook with { RunbookHashBlake2b = new string('0', 64) } };
        Action act = () => SlateRefreshDeltaSigner.Mint(oldS, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*new-runbook-unverified*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_DeltaHash_Breaks_Verify()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        var forged = d with { DeltaHashBlake2b = new string('0', 64) };
        SlateRefreshDeltaSigner.Verify(forged, oldS, newS, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_AddedList_Breaks_Verify()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        var forged = d with { AddedFilmIds = System.Collections.Immutable.ImmutableArray.Create("zz") };
        SlateRefreshDeltaSigner.Verify(forged, oldS, newS, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_NetGrowth_Breaks_Verify()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        var forged = d with { NetGrowth = d.NetGrowth + 1 };
        SlateRefreshDeltaSigner.Verify(forged, oldS, newS, E, N).Should().BeFalse();
    }
    [Fact] public void Swapped_Slate_Order_Breaks_Verify()
    {
        if (!Active) return;
        var oldS = Slate("aa", "bb"); var newS = Slate("aa", "cc");
        var d = SlateRefreshDeltaSigner.Mint(oldS, newS, D, E, N);
        // Try to verify with old/new swapped — added/removed flip → mismatch.
        SlateRefreshDeltaSigner.Verify(d, newS, oldS, E, N).Should().BeFalse();
    }
}
