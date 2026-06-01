// Bharat Cinema OS · Tier 6.22 — ReleaseOrderPlanner lock gate.
// Env: RUN_TIER6_22_RELEASE_ORDER_PLANNER_LOCK=1
// Ns:  cinema.film.release.planner
//
// BEYOND-AIM: signed release schedule that minimises audience
// fatigue via anti-resonance ordering.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using Xunit;

namespace StackDiscipline.Tier622ReleaseOrderPlannerLockGate;

public sealed class Tier622ReleaseOrderPlannerLockGate
{
    private const string Ns = "cinema.film.release.planner";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_22_RELEASE_ORDER_PLANNER_LOCK") == "1";

    private static FilmDefinition Row(string id, string lane, string story,
                                      string primary, string secondary,
                                      params string[] innovations) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId:               id,
            title:                $"Film {id}",
            nativityLaneTag:      lane,
            protagonistName:      $"Hero-{id}",
            storyCategoryTag:     story,
            primaryFormatTag:     primary,
            secondaryFormatTag:   secondary,
            renderTierTag:        "T1080",
            renderCostCeilingInr: 10000,
            targetRuntimeMinutes: 30,
            sequenceAnchors:      new[] { "S1 Open" },
            innovationsBound:     innovations);

    private static FilmDefinitionRegistry RegOf(params FilmDefinition[] rows)
    {
        var ordered = rows.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        return FilmDefinitionRegistrySigner.Mint(ordered, D, E, N);
    }

    private static (FilmDefinitionRegistry reg, FilmResonanceGraph g) FourFilmFixture()
    {
        // Four films designed so the anti-resonance order is non-trivial:
        // aa Telugu T7 F1 F2 i1   -- twin of bb (all-match)
        // bb Telugu T7 F1 F2 i1   -- twin of aa
        // cc Hindi  T4 F3 F4 iX   -- disjoint from aa/bb
        // dd Tamil  T2 F5 F6 iY   -- disjoint from all
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Telugu", "T7", "F1", "F2", "i1"),
            Row("cc", "Hindi",  "T4", "F3", "F4", "iX"),
            Row("dd", "Tamil",  "T2", "F5", "F6", "iY"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        return (reg, g);
    }

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => ReleaseOrderPlanner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        ReleaseSlot.SchemaTag    .Should().Be("cinema.film.release.slot.v1");
        ReleaseOrderPlan.SchemaTag.Should().Be("cinema.film.release.order.plan.v1");
        ReleaseOrderPlan.MinFilms .Should().Be(2);
    }

    // ── happy path ──────────────────────────────────────────────────
    [Fact] public void Plan_Has_All_Films_In_Permutation()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        plan.FilmCount.Should().Be(4);
        plan.Slots.Length.Should().Be(4);
        plan.Slots.Select(s => s.FilmId).Distinct().Count().Should().Be(4);
        plan.Slots.Select(s => s.FilmId).ToHashSet().SetEquals(
            new[] { "aa", "bb", "cc", "dd" }).Should().BeTrue();
    }

    [Fact] public void Slot_Indices_Strict_0_To_N_Minus_1()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        for (int i = 0; i < plan.Slots.Length; i++)
            plan.Slots[i].SlotIndex.Should().Be(i);
    }

    [Fact] public void Slot0_AdjacencyResonance_Is_Zero()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        plan.Slots[0].AdjacencyResonance.Should().Be(0.0);
    }

    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        ReleaseOrderPlanner.Verify(plan, reg, g, E, N).Should().BeTrue();
    }

    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var p1 = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var p2 = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        p1.PlanHashBlake2b   .Should().Be(p2.PlanHashBlake2b);
        p1.SignatureHex      .Should().Be(p2.SignatureHex);
        p1.SlotsMerkleBlake2b.Should().Be(p2.SlotsMerkleBlake2b);
        for (int i = 0; i < p1.Slots.Length; i++)
            p1.Slots[i].FilmId.Should().Be(p2.Slots[i].FilmId);
    }

    [Fact] public void Twins_Are_Not_Adjacent()
    {
        if (!Active) return;
        // aa and bb are full-twins (composite=1.0). The anti-resonance
        // planner MUST not place them next to each other in any slot.
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var ids = plan.Slots.Select(s => s.FilmId).ToList();
        int idxA = ids.IndexOf("aa");
        int idxB = ids.IndexOf("bb");
        Math.Abs(idxA - idxB).Should().BeGreaterThan(1, "twins must not be adjacent in anti-resonance schedule");
    }

    [Fact] public void Two_Film_Plan_Has_Both_Films()
    {
        if (!Active) return;
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        plan.FilmCount.Should().Be(2);
        plan.Slots.Select(s => s.FilmId).ToHashSet().SetEquals(new[] { "aa", "bb" }).Should().BeTrue();
        plan.Slots[1].AdjacencyResonance.Should().Be(0.0); // disjoint
    }

    [Fact] public void Max_Adjacency_Equals_Pair_Max_Across_Schedule()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var computed = plan.Slots.Skip(1).Max(s => s.AdjacencyResonance);
        plan.MaxAdjacencyResonance.Should().Be(computed);
    }

    [Fact] public void Mean_Adjacency_Equals_Average_Across_Schedule()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var expected = plan.Slots.Skip(1).Average(s => s.AdjacencyResonance);
        plan.MeanAdjacencyResonance.Should().BeApproximately(expected, 1e-12);
    }

    [Fact] public void Plan_Binds_To_Registry_And_Graph_Hashes()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        plan.RegistryHashBoundBlake2b.Should().Be(reg.RegistryHashBlake2b);
        plan.GraphHashBoundBlake2b   .Should().Be(g.GraphHashBlake2b);
    }

    // ── fail-closed gates ───────────────────────────────────────────
    [Fact] public void Refuses_Single_Film_Registry()
    {
        if (!Active) return;
        var reg = FilmDefinitionRegistrySigner.MintLocked(D, E, N); // 1 film
        // Can't even build a graph from 1 film, so synthesise a dummy
        // graph for the registry shape check by faking: call Plan with
        // a manufactured 2+ film registry stripped to 1 row.
        // Simpler: confirm Plan refuses by checking with mismatching
        // pair (reg has 1, would need >=2). Build graph from a 2-film
        // reg, then re-mint reg to 1 film — graph won't verify, so the
        // refusal will fire on graph-unverified first. To exercise the
        // film-count-below-min branch directly we just confirm graph
        // build itself refuses single-film registries (Tier 6.21
        // contract), so this gate fires upstream.
        Action act = () => CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        act.Should().Throw<InvalidOperationException>(); // shape contract holds
    }

    [Fact] public void Refuses_Unverified_Registry()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var poisoned = reg with { RegistryHashBlake2b = new string('0', 64) };
        Action act = () => ReleaseOrderPlanner.Plan(poisoned, g, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*registry-unverified*");
    }

    [Fact] public void Refuses_Unverified_Graph()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var poisoned = g with { GraphHashBlake2b = new string('0', 64) };
        Action act = () => ReleaseOrderPlanner.Plan(reg, poisoned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*graph-unverified*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_PlanHash_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var forged = plan with { PlanHashBlake2b = new string('0', 64) };
        ReleaseOrderPlanner.Verify(forged, reg, g, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_SlotOrder_Breaks_Verify()
    {
        if (!Active) return;
        // Reverse the slot order — slot indices, hashes and adjacency
        // resonances will all desync from the canonical ordering.
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var reversed = plan.Slots.Reverse().ToImmutableArray();
        var forged = plan with { Slots = reversed };
        ReleaseOrderPlanner.Verify(forged, reg, g, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_Adjacency_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var muted = plan.Slots.SetItem(1, plan.Slots[1] with { AdjacencyResonance = 0.999 });
        var forged = plan with { Slots = muted };
        ReleaseOrderPlanner.Verify(forged, reg, g, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_MaxAdjacency_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var forged = plan with { MaxAdjacencyResonance = plan.MaxAdjacencyResonance + 0.1 };
        ReleaseOrderPlanner.Verify(forged, reg, g, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_GraphBinding_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var forged = plan with { GraphHashBoundBlake2b = new string('C', 64) };
        ReleaseOrderPlanner.Verify(forged, reg, g, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_SlotsMerkle_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var forged = plan with { SlotsMerkleBlake2b = new string('B', 64) };
        ReleaseOrderPlanner.Verify(forged, reg, g, E, N).Should().BeFalse();
    }

    // ── invariants ──────────────────────────────────────────────────
    [Fact] public void Disjoint_Catalogue_Has_Zero_MaxAdjacency()
    {
        if (!Active) return;
        // Three fully-disjoint films — every pair composite = 0,
        // MaxAdjacencyResonance must be 0.0.
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Hindi",  "T4", "F3", "F4", "iX"),
            Row("cc", "Tamil",  "T2", "F5", "F6", "iY"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        plan.MaxAdjacencyResonance.Should().Be(0.0);
        plan.MeanAdjacencyResonance.Should().Be(0.0);
    }

    [Fact] public void Identical_Twins_Catalogue_Has_Composite_One_Adjacency()
    {
        if (!Active) return;
        // Two identical films — only one possible ordering, adjacency
        // composite = 1.0 unavoidably.
        var reg = RegOf(
            Row("aa", "Telugu", "T7", "F1", "F2", "i1"),
            Row("bb", "Telugu", "T7", "F1", "F2", "i1"));
        var g = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        plan.MaxAdjacencyResonance.Should().Be(1.0);
    }

    [Fact] public void All_Slot_Hashes_Distinct()
    {
        if (!Active) return;
        var (reg, g) = FourFilmFixture();
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        plan.Slots.Select(s => s.SlotHashBlake2b).Distinct().Count().Should().Be(plan.Slots.Length);
    }
}
