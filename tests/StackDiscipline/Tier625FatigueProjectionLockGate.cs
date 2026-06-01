// Bharat Cinema OS · Tier 6.25 — AudienceFatigueProjector lock gate.
// Env: RUN_TIER6_25_FATIGUE_PROJECTION_LOCK=1
// Ns:  cinema.film.audience.fatigue.projection

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.AudienceTwinRegen.V1;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Fatigue;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using Xunit;

namespace StackDiscipline.Tier625FatigueProjectionLockGate;

public sealed class Tier625FatigueProjectionLockGate
{
    private const string Ns = "cinema.film.audience.fatigue.projection";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_25_FATIGUE_PROJECTION_LOCK") == "1";

    private static FilmDefinition Row(string id, string lane, string story, string p1, string p2) =>
        FilmDefinitionRegistrySigner.BuildRow(
            filmId:               id,
            title:                $"Film {id}",
            nativityLaneTag:      lane,
            protagonistName:      $"Hero-{id}",
            storyCategoryTag:     story,
            primaryFormatTag:     p1,
            secondaryFormatTag:   p2,
            renderTierTag:        "T1080",
            renderCostCeilingInr: 1000,
            targetRuntimeMinutes: 30,
            sequenceAnchors:      new[] { "S1 Open" },
            innovationsBound:     new[] { $"i-{id}" });

    private static (FilmDefinitionRegistry reg, FilmResonanceGraph g, ReleaseOrderPlan plan)
        DisjointCatalogue()
    {
        // 3 films with zero overlap on lane/story/format/innovations.
        // The release planner places them adjacency-resonance=0 for slots 1,2.
        var rows = new[] {
            Row("aa", "Telugu",  "T1", "F1", "F2"),
            Row("bb", "Hindi",   "T2", "F3", "F4"),
            Row("cc", "Tamil",   "T3", "F5", "F6"),
        }.OrderBy(x => x.FilmId, StringComparer.Ordinal).ToList();
        var reg  = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
        var g    = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        return (reg, g, plan);
    }

    private static (FilmDefinitionRegistry reg, FilmResonanceGraph g, ReleaseOrderPlan plan)
        IdenticalTwinPair()
    {
        // Two films with IDENTICAL axes => AdjacencyResonance = 1.0.
        // Share the innovation tag so Jaccard = 1.0 (otherwise composite drops to 0.75).
        var rows = new[] {
            FilmDefinitionRegistrySigner.BuildRow(
                filmId: "aa", title: "Film aa", nativityLaneTag: "Telugu", protagonistName: "Hero-aa",
                storyCategoryTag: "T1", primaryFormatTag: "F1", secondaryFormatTag: "F2",
                renderTierTag: "T1080", renderCostCeilingInr: 1000, targetRuntimeMinutes: 30,
                sequenceAnchors: new[] { "S1 Open" }, innovationsBound: new[] { "i-shared" }),
            FilmDefinitionRegistrySigner.BuildRow(
                filmId: "bb", title: "Film bb", nativityLaneTag: "Telugu", protagonistName: "Hero-bb",
                storyCategoryTag: "T1", primaryFormatTag: "F1", secondaryFormatTag: "F2",
                renderTierTag: "T1080", renderCostCeilingInr: 1000, targetRuntimeMinutes: 30,
                sequenceAnchors: new[] { "S1 Open" }, innovationsBound: new[] { "i-shared" }),
        };
        var reg  = FilmDefinitionRegistrySigner.Mint(rows, D, E, N);
        var g    = CrossFilmResonanceGraphSigner.Build(reg, D, E, N);
        var plan = ReleaseOrderPlanner.Plan(reg, g, D, E, N);
        return (reg, g, plan);
    }

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => AudienceFatigueProjector.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        FatigueSlot.SchemaTag                .Should().Be("cinema.film.audience.fatigue.slot.v1");
        AudienceFatigueProjection.SchemaTag  .Should().Be("cinema.film.audience.fatigue.projection.v1");
    }
    [Fact] public void Reuses_RegenBucket_Ceilings()
    {
        // Charter check: fatigue projection MUST quote the same bucket
        // lattice as Tier 6.7 live regen, so operator sees one ladder.
        AudienceTwinRegenPlan.LowCeiling   .Should().Be(0.05);
        AudienceTwinRegenPlan.MediumCeiling.Should().Be(0.15);
        AudienceTwinRegenPlan.HighCeiling  .Should().Be(0.30);
        AudienceTwinRegenPlan.RetuneCapMin .Should().Be(0.10);
        AudienceTwinRegenPlan.RetuneCapMax .Should().Be(0.50);
    }

    // ── classify pure-function ──────────────────────────────────────
    [Fact] public void Classify_Low_When_Resonance_Below_005()
    {
        if (!Active) return;
        var (ord, tag, trig, cap) = AudienceFatigueProjector.Classify(0.0);
        ord.Should().Be((int)RegenPriority.Low);
        tag.Should().Be("low");
        trig.Should().BeFalse();
        cap.Should().Be(AudienceTwinRegenPlan.RetuneCapMin);
    }
    [Fact] public void Classify_Medium_Mid_Band()
    {
        if (!Active) return;
        var (ord, tag, trig, _) = AudienceFatigueProjector.Classify(0.10);
        ord.Should().Be((int)RegenPriority.Medium);
        tag.Should().Be("medium");
        trig.Should().BeTrue();
    }
    [Fact] public void Classify_High_Mid_Band()
    {
        if (!Active) return;
        var (ord, tag, trig, _) = AudienceFatigueProjector.Classify(0.20);
        ord.Should().Be((int)RegenPriority.High);
        tag.Should().Be("high");
        trig.Should().BeTrue();
    }
    [Fact] public void Classify_Critical_When_Resonance_Ge_030()
    {
        if (!Active) return;
        var (ord, tag, trig, cap) = AudienceFatigueProjector.Classify(1.0);
        ord.Should().Be((int)RegenPriority.Critical);
        tag.Should().Be("critical");
        trig.Should().BeTrue();
        cap.Should().Be(AudienceTwinRegenPlan.RetuneCapMax); // clamp(0.5, [0.10, 0.50])
    }

    // ── happy paths ─────────────────────────────────────────────────
    [Fact] public void Disjoint_Catalogue_All_Low_Priority_No_Triggers()
    {
        if (!Active) return;
        var (reg, g, plan) = DisjointCatalogue();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        proj.MaxPriorityOrdinal.Should().Be((int)RegenPriority.Low);
        proj.RegenTriggerCount .Should().Be(0);
        proj.Slots.Should().OnlyContain(s => s.PriorityOrdinal == (int)RegenPriority.Low);
    }
    [Fact] public void Twin_Pair_Critical_Adjacency_Triggers_Regen()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        // slot0 = Low (no predecessor), slot1 = Critical (AdjacencyResonance=1.0).
        proj.SlotCount.Should().Be(2);
        proj.Slots[0].PriorityOrdinal.Should().Be((int)RegenPriority.Low);
        proj.Slots[0].TriggerRegen   .Should().BeFalse();
        proj.Slots[1].PriorityOrdinal.Should().Be((int)RegenPriority.Critical);
        proj.Slots[1].TriggerRegen   .Should().BeTrue();
        proj.Slots[1].AxisRetuneCap  .Should().Be(AudienceTwinRegenPlan.RetuneCapMax);
        proj.MaxPriorityOrdinal      .Should().Be((int)RegenPriority.Critical);
        proj.RegenTriggerCount       .Should().Be(1);
    }
    [Fact] public void Slot_FilmIds_And_Indices_Mirror_Release_Plan()
    {
        if (!Active) return;
        var (reg, g, plan) = DisjointCatalogue();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        proj.Slots.Select(s => s.FilmId)   .Should().Equal(plan.Slots.Select(s => s.FilmId));
        proj.Slots.Select(s => s.SlotIndex).Should().Equal(plan.Slots.Select(s => s.SlotIndex));
    }
    [Fact] public void Slot0_Has_Zero_Adjacency_Regardless_Of_Catalogue()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        proj.Slots[0].AdjacencyResonance.Should().Be(0.0);
    }
    [Fact] public void Round_Trip_Verifies()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        AudienceFatigueProjector.Verify(proj, reg, g, plan, E, N).Should().BeTrue();
    }
    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var (reg, g, plan) = DisjointCatalogue();
        var a = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var b = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        a.ProjectionHashBlake2b.Should().Be(b.ProjectionHashBlake2b);
        a.SignatureHex         .Should().Be(b.SignatureHex);
    }
    [Fact] public void Bound_To_Registry_And_ReleasePlan_Hashes()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        proj.RegistryHashBoundBlake2b   .Should().Be(reg.RegistryHashBlake2b);
        proj.ReleasePlanHashBoundBlake2b.Should().Be(plan.PlanHashBlake2b);
    }

    // ── fail-closed ─────────────────────────────────────────────────
    [Fact] public void Refuses_Unverified_Registry()
    {
        if (!Active) return;
        var (reg, g, plan) = DisjointCatalogue();
        var poisoned = reg with { RegistryHashBlake2b = new string('0', 64) };
        Action act = () => AudienceFatigueProjector.Project(poisoned, g, plan, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*registry-unverified*");
    }
    [Fact] public void Refuses_Unverified_ReleasePlan()
    {
        if (!Active) return;
        var (reg, g, plan) = DisjointCatalogue();
        var poisoned = plan with { PlanHashBlake2b = new string('0', 64) };
        Action act = () => AudienceFatigueProjector.Project(reg, g, poisoned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*release-plan-unverified*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_Priority_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var bumped = proj.Slots.SetItem(0, proj.Slots[0] with { PriorityOrdinal = (int)RegenPriority.Critical, PriorityTag = "critical", TriggerRegen = true });
        var forged = proj with { Slots = bumped };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_TriggerRegen_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var muted = proj.Slots.SetItem(1, proj.Slots[1] with { TriggerRegen = false });
        var forged = proj with { Slots = muted };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Adjacency_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var muted = proj.Slots.SetItem(1, proj.Slots[1] with { AdjacencyResonance = 0.0 });
        var forged = proj with { Slots = muted };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_MaxPriority_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var forged = proj with { MaxPriorityOrdinal = (int)RegenPriority.Low };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_TriggerCount_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var forged = proj with { RegenTriggerCount = proj.RegenTriggerCount + 1 };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_ProjectionHash_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var forged = proj with { ProjectionHashBlake2b = new string('0', 64) };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_RegistryBinding_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var forged = proj with { RegistryHashBoundBlake2b = new string('A', 64) };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_ReleasePlanBinding_Breaks_Verify()
    {
        if (!Active) return;
        var (reg, g, plan) = IdenticalTwinPair();
        var proj = AudienceFatigueProjector.Project(reg, g, plan, D, E, N);
        var forged = proj with { ReleasePlanHashBoundBlake2b = new string('C', 64) };
        AudienceFatigueProjector.Verify(forged, reg, g, plan, E, N).Should().BeFalse();
    }
}
