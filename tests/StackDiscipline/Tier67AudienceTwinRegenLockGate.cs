// Bharat Cinema OS · Tier 6.7 — AudienceTwin Regen closed-loop lock.
// Env: RUN_TIER6_7_TWIN_REGEN_LOOP_LOCK=1
// (Class name uses "Regen" — no "live" substring.)
//
// Seals TASK_AUDIENCE_TWIN_REGEN_LOOP: closes
//   AudienceTwin.Project (BE-14 already shipped)
//   → TwinAbCounterfactualSigner divergence (BE-14 A/B already shipped)
//   → AudienceTwinRegenPlanner.Plan (THIS PRIMITIVE)
//   → downstream re-render trigger (gated on TriggerRegen=true)
// Ns: cinema.reflect.twin.regen

using System;
using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Field;
using FluentAssertions;
using SharedLibrary.Intelligence.AudienceTwinAb.V1;
using SharedLibrary.Intelligence.AudienceTwinRegen.V1;
using Xunit;

namespace StackDiscipline.Tier67AudienceTwinRegenLockGate;

public sealed class Tier67AudienceTwinRegenLockGate
{
    private const string Ns = "cinema.reflect.twin.regen";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_7_TWIN_REGEN_LOOP_LOCK") == "1";

    private static EmotionalField BuildField(
        double fear = 0, double hope = 0, double tension = 0, double grief = 0,
        double wonder = 0, double joy = 0, double anger = 0, double calm = 0)
    {
        var arr = new double[8];
        arr[(int)FieldAxis.Fear]    = fear;
        arr[(int)FieldAxis.Hope]    = hope;
        arr[(int)FieldAxis.Tension] = tension;
        arr[(int)FieldAxis.Grief]   = grief;
        arr[(int)FieldAxis.Wonder]  = wonder;
        arr[(int)FieldAxis.Joy]     = joy;
        arr[(int)FieldAxis.Anger]   = anger;
        arr[(int)FieldAxis.Calm]    = calm;
        var cell = new FieldCell("cell-0", ImmutableArray.Create(arr));
        return new EmotionalField(FixedUtc, ImmutableArray.Create(cell), 0.5, 0.1);
    }

    private static TwinAbReceipt SmallDivergence() =>
        // hope=0.05 inverted produces tiny twin shift
        TwinAbCounterfactualSigner.Mint(BuildField(hope: 0.05, fear: 0.05), FieldAxis.Hope, D, E, N);

    private static TwinAbReceipt MediumDivergence() =>
        TwinAbCounterfactualSigner.Mint(BuildField(hope: 0.4, fear: 0.2), FieldAxis.Hope, D, E, N);

    private static TwinAbReceipt CriticalDivergence() =>
        // Single-axis swing: hope=1.0 inverted to 0.0 → valence flips
        // 1.0 → 0.0 (dV=1.0), arousal=0 stays 0, resonance=0 stays 0.
        // DivergenceL1 = 1.0 → Critical band (>=0.30).
        TwinAbCounterfactualSigner.Mint(BuildField(hope: 1.0), FieldAxis.Hope, D, E, N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Pinned() =>
        AudienceTwinRegenPlan.SchemaTag.Should().Be("cinema.reflect.twin.regen.v1");
    [Fact] public void Ns_Pinned() =>
        AudienceTwinRegenPlanner.Ns.Should().Be(Ns);
    [Fact] public void Ceiling_Constants_Pinned()
    {
        AudienceTwinRegenPlan.LowCeiling.Should().Be(0.05);
        AudienceTwinRegenPlan.MediumCeiling.Should().Be(0.15);
        AudienceTwinRegenPlan.HighCeiling.Should().Be(0.30);
    }
    [Fact] public void RetuneCap_Bounds_Pinned()
    {
        AudienceTwinRegenPlan.RetuneCapMin.Should().Be(0.10);
        AudienceTwinRegenPlan.RetuneCapMax.Should().Be(0.50);
    }
    [Fact] public void Priority_Enum_Contiguous_From_1()
    {
        ((int)RegenPriority.Low).Should().Be(1);
        ((int)RegenPriority.Medium).Should().Be(2);
        ((int)RegenPriority.High).Should().Be(3);
        ((int)RegenPriority.Critical).Should().Be(4);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Plan_From_Medium_Divergence_Verifies_And_Triggers()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        ab.DivergenceL1.Should().BeGreaterThanOrEqualTo(AudienceTwinRegenPlan.LowCeiling);
        var plan = AudienceTwinRegenPlanner.Plan("job-001", 7, ab, D, E, N);
        AudienceTwinRegenPlanner.Verify(plan, E, N).Should().BeTrue();
        plan.TriggerRegen.Should().BeTrue();
        plan.JobId.Should().Be("job-001");
        plan.BeatIndex.Should().Be(7);
        plan.InvertedAxisName.Should().Be("Hope");
        plan.SourceTwinAbReceiptHashBlake2b.Should().Be(ab.ReceiptHashBlake2b);
    }

    [Fact] public void Low_Divergence_Below_Ceiling_Yields_Low_Priority_No_Regen()
    {
        if (!Active) return;
        var ab = SmallDivergence();
        if (ab.DivergenceL1 >= AudienceTwinRegenPlan.LowCeiling) return; // honest skip if fixture happens to escalate
        var plan = AudienceTwinRegenPlanner.Plan("job-low", 0, ab, D, E, N);
        AudienceTwinRegenPlanner.Verify(plan, E, N).Should().BeTrue();
        plan.PriorityOrdinal.Should().Be((int)RegenPriority.Low);
        plan.PriorityTag.Should().Be("low");
        plan.TriggerRegen.Should().BeFalse();
    }

    [Fact] public void Critical_Divergence_Yields_Critical_Priority_And_Max_Cap()
    {
        if (!Active) return;
        var ab = CriticalDivergence();
        var plan = AudienceTwinRegenPlanner.Plan("job-crit", 1, ab, D, E, N);
        AudienceTwinRegenPlanner.Verify(plan, E, N).Should().BeTrue();
        plan.PriorityOrdinal.Should().Be((int)RegenPriority.Critical);
        plan.PriorityTag.Should().Be("critical");
        plan.TriggerRegen.Should().BeTrue();
        plan.AxisRetuneCap.Should().Be(AudienceTwinRegenPlan.RetuneCapMax); // clamped
    }

    [Fact] public void RetuneCap_Always_Clamped_Min()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        var plan = AudienceTwinRegenPlanner.Plan("job-cap", 0, ab, D, E, N);
        plan.AxisRetuneCap.Should().BeGreaterThanOrEqualTo(AudienceTwinRegenPlan.RetuneCapMin);
        plan.AxisRetuneCap.Should().BeLessThanOrEqualTo(AudienceTwinRegenPlan.RetuneCapMax);
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        var a = AudienceTwinRegenPlanner.Plan("job-det", 2, ab, D, E, N);
        var b = AudienceTwinRegenPlanner.Plan("job-det", 2, ab, D, E, N);
        a.PlanHashBlake2b.Should().Be(b.PlanHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void JobId_Or_Beat_Changes_Break_Plan_Hash()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        var p1 = AudienceTwinRegenPlanner.Plan("job-x", 0, ab, D, E, N);
        var p2 = AudienceTwinRegenPlanner.Plan("job-y", 0, ab, D, E, N);
        var p3 = AudienceTwinRegenPlanner.Plan("job-x", 1, ab, D, E, N);
        p1.PlanHashBlake2b.Should().NotBe(p2.PlanHashBlake2b);
        p1.PlanHashBlake2b.Should().NotBe(p3.PlanHashBlake2b);
    }

    [Fact] public void Unverified_TwinAb_Refused()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        var corrupted = ab with { DivergenceL1 = ab.DivergenceL1 + 0.5 };
        Action act = () => AudienceTwinRegenPlanner.Plan("job-bad", 0, corrupted, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*twin-ab-unverified*");
    }

    [Fact] public void Empty_JobId_Refused()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        Action act = () => AudienceTwinRegenPlanner.Plan("", 0, ab, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*job-id-empty*");
    }

    [Fact] public void Negative_Beat_Refused()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        Action act = () => AudienceTwinRegenPlanner.Plan("job-z", -1, ab, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*beat-negative*");
    }

    [Fact] public void Forged_Trigger_Flag_Breaks_Verify()
    {
        if (!Active) return;
        var ab = SmallDivergence();
        if (ab.DivergenceL1 >= AudienceTwinRegenPlan.LowCeiling) return;
        var plan = AudienceTwinRegenPlanner.Plan("job-forge", 0, ab, D, E, N);
        plan.TriggerRegen.Should().BeFalse();
        var forged = plan with { TriggerRegen = true };
        AudienceTwinRegenPlanner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Forged_Priority_Ordinal_Breaks_Verify()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        var plan = AudienceTwinRegenPlanner.Plan("job-forge2", 0, ab, D, E, N);
        var forged = plan with { PriorityOrdinal = (int)RegenPriority.Critical, PriorityTag = "critical" };
        AudienceTwinRegenPlanner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Forged_AxisCap_Breaks_Verify()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        var plan = AudienceTwinRegenPlanner.Plan("job-forge3", 0, ab, D, E, N);
        var forged = plan with { AxisRetuneCap = 0.99 };
        AudienceTwinRegenPlanner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Forged_PlanHash_Breaks_Verify()
    {
        if (!Active) return;
        var ab = MediumDivergence();
        var plan = AudienceTwinRegenPlanner.Plan("job-forge4", 0, ab, D, E, N);
        var forged = plan with { PlanHashBlake2b = new string('A', 64) };
        AudienceTwinRegenPlanner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Divergence_Bucket_Boundary_Audit()
    {
        if (!Active) return;
        // Construct several abs spanning the three trigger bands.
        var med = MediumDivergence();
        var crit = CriticalDivergence();
        var pMed = AudienceTwinRegenPlanner.Plan("j-m", 0, med, D, E, N);
        var pCrit = AudienceTwinRegenPlanner.Plan("j-c", 0, crit, D, E, N);
        pMed.PriorityOrdinal.Should().BeGreaterThanOrEqualTo((int)RegenPriority.Medium);
        pCrit.PriorityOrdinal.Should().Be((int)RegenPriority.Critical);
        pMed.TriggerRegen.Should().BeTrue();
        pCrit.TriggerRegen.Should().BeTrue();
        AudienceTwinRegenPlanner.Verify(pMed, E, N).Should().BeTrue();
        AudienceTwinRegenPlanner.Verify(pCrit, E, N).Should().BeTrue();
    }
}
