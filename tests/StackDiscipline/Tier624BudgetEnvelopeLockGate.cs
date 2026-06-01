// Bharat Cinema OS · Tier 6.24 — BudgetEnvelopePlanner lock gate.
// Env: RUN_TIER6_24_BUDGET_ENVELOPE_LOCK=1
// Ns:  cinema.film.budget.envelope

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Film.V1.Budget;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using Xunit;

namespace StackDiscipline.Tier624BudgetEnvelopeLockGate;

public sealed class Tier624BudgetEnvelopeLockGate
{
    private const string Ns = "cinema.film.budget.envelope";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_24_BUDGET_ENVELOPE_LOCK") == "1";

    private static FilmDefinition Row(string id, int costInr, string lane, string story,
                                      string primary, string secondary) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId:               id,
            title:                $"Film {id}",
            nativityLaneTag:      lane,
            protagonistName:      $"Hero-{id}",
            storyCategoryTag:     story,
            primaryFormatTag:     primary,
            secondaryFormatTag:   secondary,
            renderTierTag:        "T1080",
            renderCostCeilingInr: costInr,
            targetRuntimeMinutes: 30,
            sequenceAnchors:      new[] { "S1 Open" },
            innovationsBound:     new[] { $"i-{id}" });

    private static (FilmDefinitionRegistry reg, FilmResonanceGraph g, ReleaseOrderPlan plan)
        FourFilmFixture()
    {
        var rows = new[] {
            Row("aa", 10000, "Telugu", "T7", "F1", "F2"),
            Row("bb", 25000, "Hindi",  "T4", "F3", "F4"),
            Row("cc",  5000, "Tamil",  "T2", "F5", "F6"),
            Row("dd", 80000, "Marathi","T1", "F7", "F8")
        }.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg  = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
        var g    = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        return (reg, g, plan);
    }

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => BudgetEnvelopePlanner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        BudgetSlot.SchemaTag     .Should().Be("cinema.film.budget.slot.v1");
        BudgetEnvelope.SchemaTag .Should().Be("cinema.film.budget.envelope.v1");
    }

    // ── happy paths ─────────────────────────────────────────────────
    [Fact] public void Total_Budget_Equals_Sum_Of_Per_Film_Cost()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        env.TotalBudgetInr.Should().Be(10000 + 25000 + 5000 + 80000);
    }

    [Fact] public void Max_Single_Slot_Equals_Most_Expensive_Film()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        env.MaxSingleSlotInr.Should().Be(80000);
    }

    [Fact] public void Mean_Equals_Integer_Division()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        env.MeanSlotInr.Should().Be((10000 + 25000 + 5000 + 80000) / 4);
    }

    [Fact] public void Cumulative_Cost_Is_Strictly_Non_Decreasing()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        for (int i = 1; i < env.Slots.Length; i++)
            env.Slots[i].CumulativeCostInr.Should().BeGreaterThanOrEqualTo(env.Slots[i - 1].CumulativeCostInr);
        env.Slots.Last().CumulativeCostInr.Should().Be(env.TotalBudgetInr);
    }

    [Fact] public void Slot_FilmIds_Mirror_Release_Plan_Exactly()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        env.Slots.Select(s => s.FilmId).Should().Equal(plan.Slots.Select(s => s.FilmId));
    }

    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        BudgetEnvelopePlanner.Verify(env, reg, g, plan, E, N).Should().BeTrue();
    }

    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var a = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var b = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        a.EnvelopeHashBlake2b.Should().Be(b.EnvelopeHashBlake2b);
        a.SignatureHex       .Should().Be(b.SignatureHex);
        a.SlotsMerkleBlake2b .Should().Be(b.SlotsMerkleBlake2b);
    }

    [Fact] public void Envelope_Binds_To_Registry_And_ReleasePlan_Hashes()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        env.RegistryHashBoundBlake2b   .Should().Be(reg.RegistryHashBlake2b);
        env.ReleasePlanHashBoundBlake2b.Should().Be(plan.PlanHashBlake2b);
    }

    // ── fail-closed gates ───────────────────────────────────────────
    [Fact] public void Refuses_Unverified_Registry()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var poisoned = reg with { RegistryHashBlake2b = new string('0', 64) };
        Action act = () => BudgetEnvelopePlanner.Plan(poisoned, g, plan, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*registry-unverified*");
    }
    [Fact] public void Refuses_Unverified_ReleasePlan()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var poisoned = plan with { PlanHashBlake2b = new string('0', 64) };
        Action act = () => BudgetEnvelopePlanner.Plan(reg, g, poisoned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*release-plan-unverified*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_EnvelopeHash_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var forged = env with { EnvelopeHashBlake2b = new string('0', 64) };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_SlotCost_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var muted = env.Slots.SetItem(0, env.Slots[0] with { SlotCostInr = env.Slots[0].SlotCostInr + 1 });
        var forged = env with { Slots = muted };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Cumulative_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var muted = env.Slots.SetItem(0, env.Slots[0] with { CumulativeCostInr = env.Slots[0].CumulativeCostInr + 1 });
        var forged = env with { Slots = muted };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_TotalBudget_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var forged = env with { TotalBudgetInr = env.TotalBudgetInr + 1 };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_MaxSingleSlot_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var forged = env with { MaxSingleSlotInr = env.MaxSingleSlotInr + 1 };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Merkle_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var forged = env with { SlotsMerkleBlake2b = new string('B', 64) };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_RegistryBinding_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var forged = env with { RegistryHashBoundBlake2b = new string('A', 64) };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_ReleasePlanBinding_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        var forged = env with { ReleasePlanHashBoundBlake2b = new string('C', 64) };
        BudgetEnvelopePlanner.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }

    // ── invariants ──────────────────────────────────────────────────
    [Fact] public void All_Slot_Hashes_Distinct_For_Heterogeneous_Catalogue()
    {
        if (!Active) return;
        var (reg, g, plan) = FourFilmFixture();
        var env = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        env.Slots.Select(s => s.SlotHashBlake2b).Distinct().Count().Should().Be(env.Slots.Length);
    }

    [Fact] public void Two_Film_Plan_Has_Two_Slots()
    {
        if (!Active) return;
        var rows = new[] {
            Row("aa", 1000, "Telugu", "T7", "F1", "F2"),
            Row("bb", 2000, "Hindi",  "T4", "F3", "F4")
        }.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg  = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
        var g    = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        var env  = BudgetEnvelopePlanner.Plan(reg, g, plan, D, E, N);
        env.SlotCount.Should().Be(2);
        env.TotalBudgetInr.Should().Be(3000);
        env.MaxSingleSlotInr.Should().Be(2000);
        env.MeanSlotInr.Should().Be(1500);
    }
}
