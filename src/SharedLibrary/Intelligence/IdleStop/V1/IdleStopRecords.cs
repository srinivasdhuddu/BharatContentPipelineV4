// Bharat Cinema OS · Tier 2.16 · Stream11 4-layer idle-stop records.
//
// Defence-in-depth guardrails for cloud-GPU spend. Four layers
// (L1 job-cap, L2 heartbeat-idle, L3 cost-budget, L4 cron-sweep) per
// AIM §16 (Quality + Budget + Innovation). Sealed primary-ctor only.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.IdleStop.V1;

public enum IdleStopLayer
{
    L1JobCap         = 1,
    L2HeartbeatIdle  = 2,
    L3CostCircuit    = 3,
    L4CronSweep      = 4,
}

public sealed record JobCapPolicy(
    int MaxGpuMinutes)
{
    public const string SchemaTag = "cinema.idlestop.l1.job-cap.v1";
    public const int    LockedDefaultMinutes = 60;
}

public sealed record HeartbeatWindow(
    int HeartbeatPeriodSeconds,
    int IdleThresholdSeconds)
{
    public const string SchemaTag = "cinema.idlestop.l2.heartbeat-window.v1";
    public const int    LockedDefaultPeriodSeconds   = 30;
    public const int    LockedDefaultIdleSeconds     = 90;
}

public sealed record CostBudgetCircuit(
    string JobId,
    long   BudgetMicroUsd,
    long   SpentMicroUsd)
{
    public const string SchemaTag = "cinema.idlestop.l3.cost-circuit.v1";
}

public sealed record CronSweepCadence(
    int PollIntervalMinutes)
{
    public const string SchemaTag = "cinema.idlestop.l4.cron-cadence.v1";
    public const int    LockedDefaultPollMinutes = 5;
}

public sealed record IdleStopDecision(
    IdleStopLayer Layer,
    int           LayerOrdinal,
    string        LayerName,
    bool          ShouldStop,
    string        ReasonTag)
{
    public const string SchemaTag = "cinema.idlestop.decision.v1";
}

public sealed record IdleStopReceipt(
    string  Schema,
    string  JobId,
    IReadOnlyList<IdleStopDecision> Decisions,
    int     LayerCount,
    bool    AnyStop,
    string  DecisionListHashBlake2b,
    string  ReceiptHashBlake2b,
    string  SignatureHex)
{
    public const string SchemaTag       = "cinema.idlestop.receipt.v1";
    public const int    LockedLayerCount = 4;
}
