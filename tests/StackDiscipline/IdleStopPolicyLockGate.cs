// Bharat Cinema OS · Tier 2.16 · Stream11 4-layer idle-stop lock gate.
//
// Pins L1..L4 idle-stop policy: layer order, default constants, per-layer
// evaluator semantics (stop ↔ threshold), mint→verify roundtrip, tamper
// detection, refusal on malformed inputs.
//
// 14 facts. 3 ungated + 11 env-gated under RUN_IDLE_STOP_LOCK=1.

namespace StackDiscipline.IdleStopLock;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.IdleStop.V1;
using Xunit;

public sealed class IdleStopPolicyLockGate
{
    public const string Ns      = "cinema.idlestop.policy.lock";
    public const string EnvFlag = "RUN_IDLE_STOP_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private const string JobId = "JOB-FIXED-2026-05-04";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static IdleStopReceipt MintAllUnder()
    {
        var l1 = IdleStopPolicySigner.EvaluateL1(elapsedGpuMinutes: 10, new JobCapPolicy(JobCapPolicy.LockedDefaultMinutes));
        var l2 = IdleStopPolicySigner.EvaluateL2(secondsSinceLastHeartbeat: 10,
            new HeartbeatWindow(HeartbeatWindow.LockedDefaultPeriodSeconds, HeartbeatWindow.LockedDefaultIdleSeconds));
        var l3 = IdleStopPolicySigner.EvaluateL3(new CostBudgetCircuit(JobId, BudgetMicroUsd: 1_000_000, SpentMicroUsd: 200_000));
        var l4 = IdleStopPolicySigner.EvaluateL4(jobActive: true, minutesSinceLastJob: 0,
            new CronSweepCadence(CronSweepCadence.LockedDefaultPollMinutes));
        return IdleStopPolicySigner.MintReceipt(JobId, l1, l2, l3, l4, D, E, N);
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_IDS_1_schema_tags_pinned()
    {
        JobCapPolicy.SchemaTag      .Should().Be("cinema.idlestop.l1.job-cap.v1",          Reason("l1-schema-drift"));
        HeartbeatWindow.SchemaTag   .Should().Be("cinema.idlestop.l2.heartbeat-window.v1", Reason("l2-schema-drift"));
        CostBudgetCircuit.SchemaTag .Should().Be("cinema.idlestop.l3.cost-circuit.v1",     Reason("l3-schema-drift"));
        CronSweepCadence.SchemaTag  .Should().Be("cinema.idlestop.l4.cron-cadence.v1",     Reason("l4-schema-drift"));
        IdleStopDecision.SchemaTag  .Should().Be("cinema.idlestop.decision.v1",            Reason("decision-schema-drift"));
        IdleStopReceipt.SchemaTag   .Should().Be("cinema.idlestop.receipt.v1",             Reason("receipt-schema-drift"));
    }

    [Fact]
    public void G_IDS_2_default_constants_pinned()
    {
        JobCapPolicy.LockedDefaultMinutes              .Should().Be(60, Reason("l1-default-drift"));
        HeartbeatWindow.LockedDefaultPeriodSeconds     .Should().Be(30, Reason("l2-period-drift"));
        HeartbeatWindow.LockedDefaultIdleSeconds       .Should().Be(90, Reason("l2-idle-drift"));
        CronSweepCadence.LockedDefaultPollMinutes      .Should().Be(5,  Reason("l4-poll-drift"));
        IdleStopReceipt.LockedLayerCount               .Should().Be(4,  Reason("layer-count-drift"));
    }

    [Fact]
    public void G_IDS_3_layer_order_and_ns_pinned()
    {
        IdleStopPolicySigner.Ns.Should().Be("cinema.idlestop.policy", Reason("ns-drift"));
        IdleStopPolicySigner.LockedLayerOrder.Count.Should().Be(4, Reason("layer-order-size"));
        IdleStopPolicySigner.LockedLayerOrder[0].Should().Be(IdleStopLayer.L1JobCap,        Reason("pos-0"));
        IdleStopPolicySigner.LockedLayerOrder[1].Should().Be(IdleStopLayer.L2HeartbeatIdle, Reason("pos-1"));
        IdleStopPolicySigner.LockedLayerOrder[2].Should().Be(IdleStopLayer.L3CostCircuit,   Reason("pos-2"));
        IdleStopPolicySigner.LockedLayerOrder[3].Should().Be(IdleStopLayer.L4CronSweep,     Reason("pos-3"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_IDS_4_l1_stops_at_cap()
    {
        if (!Active) return;
        var d = IdleStopPolicySigner.EvaluateL1(60, new JobCapPolicy(60));
        d.ShouldStop.Should().BeTrue(Reason("l1-cap-not-firing"));
        d.ReasonTag.Should().Be("job-cap-exceeded", Reason("l1-reason-drift"));
    }

    [Fact]
    public void G_IDS_5_l2_stops_at_idle_threshold()
    {
        if (!Active) return;
        var w = new HeartbeatWindow(30, 90);
        IdleStopPolicySigner.EvaluateL2(89, w).ShouldStop.Should().BeFalse(Reason("l2-fires-early"));
        IdleStopPolicySigner.EvaluateL2(90, w).ShouldStop.Should().BeTrue (Reason("l2-not-firing"));
    }

    [Fact]
    public void G_IDS_6_l3_stops_when_budget_breached()
    {
        if (!Active) return;
        var c = new CostBudgetCircuit(JobId, BudgetMicroUsd: 1_000_000, SpentMicroUsd: 1_000_000);
        var d = IdleStopPolicySigner.EvaluateL3(c);
        d.ShouldStop.Should().BeTrue(Reason("l3-budget-not-firing"));
        d.ReasonTag.Should().Be("cost-budget-exceeded", Reason("l3-reason-drift"));
    }

    [Fact]
    public void G_IDS_7_l4_active_job_never_stops()
    {
        if (!Active) return;
        var d = IdleStopPolicySigner.EvaluateL4(jobActive: true, minutesSinceLastJob: 999, new CronSweepCadence(5));
        d.ShouldStop.Should().BeFalse(Reason("l4-fires-on-active-job"));
        d.ReasonTag.Should().Be("cron-sweep-job-active", Reason("l4-reason-drift"));
    }

    [Fact]
    public void G_IDS_8_l4_inactive_job_stops_after_interval()
    {
        if (!Active) return;
        var d = IdleStopPolicySigner.EvaluateL4(jobActive: false, minutesSinceLastJob: 5, new CronSweepCadence(5));
        d.ShouldStop.Should().BeTrue(Reason("l4-orphan-not-firing"));
        d.ReasonTag.Should().Be("cron-sweep-orphan-instance", Reason("l4-reason-drift-orphan"));
    }

    [Fact]
    public void G_IDS_9_l2_idle_below_period_throws()
    {
        if (!Active) return;
        Action act = () => IdleStopPolicySigner.EvaluateL2(0, new HeartbeatWindow(60, 30));
        act.Should().Throw<InvalidOperationException>(Reason("l2-bad-window-accepted"));
    }

    [Fact]
    public void G_IDS_10_negative_elapsed_throws()
    {
        if (!Active) return;
        Action act = () => IdleStopPolicySigner.EvaluateL1(-1, new JobCapPolicy(60));
        act.Should().Throw<InvalidOperationException>(Reason("l1-negative-elapsed-accepted"));
    }

    [Fact]
    public void G_IDS_11_mint_then_verify_succeeds_all_under()
    {
        if (!Active) return;
        var r = MintAllUnder();
        r.AnyStop.Should().BeFalse(Reason("any-stop-mismatch"));
        IdleStopPolicySigner.Verify(r, E, N).Should().BeTrue(Reason("verify-rejected-mint"));
    }

    [Fact]
    public void G_IDS_12_mint_records_any_stop_true_when_any_layer_stops()
    {
        if (!Active) return;
        var l1 = IdleStopPolicySigner.EvaluateL1(120, new JobCapPolicy(60));   // stop
        var l2 = IdleStopPolicySigner.EvaluateL2(10, new HeartbeatWindow(30, 90));
        var l3 = IdleStopPolicySigner.EvaluateL3(new CostBudgetCircuit(JobId, 1_000_000, 200_000));
        var l4 = IdleStopPolicySigner.EvaluateL4(true, 0, new CronSweepCadence(5));
        var r  = IdleStopPolicySigner.MintReceipt(JobId, l1, l2, l3, l4, D, E, N);
        r.AnyStop.Should().BeTrue(Reason("any-stop-not-set"));
        IdleStopPolicySigner.Verify(r, E, N).Should().BeTrue(Reason("verify-rejected-stop-receipt"));
    }

    [Fact]
    public void G_IDS_13_decision_list_hash_tamper_breaks_verify()
    {
        if (!Active) return;
        var r   = MintAllUnder();
        var bad = r with { DecisionListHashBlake2b = new string('0', r.DecisionListHashBlake2b.Length) };
        IdleStopPolicySigner.Verify(bad, E, N).Should().BeFalse(Reason("list-hash-tamper-accepted"));
    }

    [Fact]
    public void G_IDS_14_layer_count_drift_breaks_verify()
    {
        if (!Active) return;
        var r   = MintAllUnder();
        var bad = r with { LayerCount = 3 };
        IdleStopPolicySigner.Verify(bad, E, N).Should().BeFalse(Reason("layer-count-drift-accepted"));
    }
}
