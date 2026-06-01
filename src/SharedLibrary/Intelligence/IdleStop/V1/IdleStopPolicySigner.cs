// Bharat Cinema OS · Tier 2.16 · Stream11 4-layer idle-stop signer.
//
// Pure-static deterministic guardrail policy. Per-layer Evaluate
// helpers fold to one decision each; Mint assembles all 4 in
// L1..L4 ordinal order, signs receipt via Blake2b-256 + RSA. No GPU
// or network I/O — substrate is policy-only; downstream operators
// (orchestrator, cron, cost-bridge) feed inputs.
//
// Ns "cinema.idlestop.policy".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.IdleStop.V1;

public static class IdleStopPolicySigner
{
    public const string Ns = "cinema.idlestop.policy";

    public static readonly IReadOnlyList<IdleStopLayer> LockedLayerOrder = new[]
    {
        IdleStopLayer.L1JobCap,
        IdleStopLayer.L2HeartbeatIdle,
        IdleStopLayer.L3CostCircuit,
        IdleStopLayer.L4CronSweep,
    };

    public static IdleStopDecision EvaluateL1(int elapsedGpuMinutes, JobCapPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (policy.MaxGpuMinutes <= 0)
            throw new InvalidOperationException(Reason("l1-cap-non-positive"));
        if (elapsedGpuMinutes < 0)
            throw new InvalidOperationException(Reason("l1-elapsed-negative"));
        var stop = elapsedGpuMinutes >= policy.MaxGpuMinutes;
        var reason = stop ? "job-cap-exceeded" : "job-cap-under";
        return Build(IdleStopLayer.L1JobCap, stop, reason);
    }

    public static IdleStopDecision EvaluateL2(int secondsSinceLastHeartbeat, HeartbeatWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.HeartbeatPeriodSeconds <= 0 || window.IdleThresholdSeconds <= 0)
            throw new InvalidOperationException(Reason("l2-window-non-positive"));
        if (window.IdleThresholdSeconds < window.HeartbeatPeriodSeconds)
            throw new InvalidOperationException(Reason("l2-idle-below-period"));
        if (secondsSinceLastHeartbeat < 0)
            throw new InvalidOperationException(Reason("l2-elapsed-negative"));
        var stop = secondsSinceLastHeartbeat >= window.IdleThresholdSeconds;
        var reason = stop ? "heartbeat-idle-exceeded" : "heartbeat-fresh";
        return Build(IdleStopLayer.L2HeartbeatIdle, stop, reason);
    }

    public static IdleStopDecision EvaluateL3(CostBudgetCircuit circuit)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        if (string.IsNullOrEmpty(circuit.JobId))
            throw new InvalidOperationException(Reason("l3-jobid-empty"));
        if (circuit.BudgetMicroUsd <= 0)
            throw new InvalidOperationException(Reason("l3-budget-non-positive"));
        if (circuit.SpentMicroUsd < 0)
            throw new InvalidOperationException(Reason("l3-spent-negative"));
        var stop = circuit.SpentMicroUsd >= circuit.BudgetMicroUsd;
        var reason = stop ? "cost-budget-exceeded" : "cost-budget-under";
        return Build(IdleStopLayer.L3CostCircuit, stop, reason);
    }

    public static IdleStopDecision EvaluateL4(bool jobActive, int minutesSinceLastJob, CronSweepCadence cadence)
    {
        ArgumentNullException.ThrowIfNull(cadence);
        if (cadence.PollIntervalMinutes <= 0)
            throw new InvalidOperationException(Reason("l4-cadence-non-positive"));
        if (minutesSinceLastJob < 0)
            throw new InvalidOperationException(Reason("l4-elapsed-negative"));
        var stop = !jobActive && minutesSinceLastJob >= cadence.PollIntervalMinutes;
        var reason = stop ? "cron-sweep-orphan-instance" : (jobActive ? "cron-sweep-job-active" : "cron-sweep-under-interval");
        return Build(IdleStopLayer.L4CronSweep, stop, reason);
    }

    public static IdleStopReceipt MintReceipt(
        string jobId,
        IdleStopDecision l1,
        IdleStopDecision l2,
        IdleStopDecision l3,
        IdleStopDecision l4,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(jobId))
            throw new InvalidOperationException(Reason("jobid-empty"));
        var decisions = new List<IdleStopDecision> { l1, l2, l3, l4 };
        for (var i = 0; i < decisions.Count; i++)
        {
            var dec = decisions[i] ?? throw new InvalidOperationException(Reason($"decision-null|pos-{i}"));
            if (dec.Layer != LockedLayerOrder[i])
                throw new InvalidOperationException(Reason($"layer-order-drift|pos-{i}"));
            if (dec.LayerOrdinal != (int)LockedLayerOrder[i])
                throw new InvalidOperationException(Reason($"layer-ordinal-mismatch|pos-{i}"));
        }

        var listKey  = string.Join("|", decisions.Select(x => $"{x.LayerOrdinal}:{x.ShouldStop}:{x.ReasonTag}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);
        var anyStop  = decisions.Any(x => x.ShouldStop);

        var draft = new IdleStopReceipt(
            Schema:                  IdleStopReceipt.SchemaTag,
            JobId:                   jobId,
            Decisions:               decisions,
            LayerCount:              decisions.Count,
            AnyStop:                 anyStop,
            DecisionListHashBlake2b: Convert.ToHexString(listHash.Digest),
            ReceiptHashBlake2b:      "",
            SignatureHex:            "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(IdleStopReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.Schema != IdleStopReceipt.SchemaTag) return false;
        if (r.LayerCount != IdleStopReceipt.LockedLayerCount) return false;
        if (r.Decisions.Count != r.LayerCount) return false;
        if (string.IsNullOrEmpty(r.JobId)) return false;
        if (string.IsNullOrEmpty(r.DecisionListHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;

        for (var i = 0; i < r.Decisions.Count; i++)
        {
            if (r.Decisions[i].Layer != LockedLayerOrder[i]) return false;
            if (r.Decisions[i].LayerOrdinal != (int)LockedLayerOrder[i]) return false;
        }
        if (r.AnyStop != r.Decisions.Any(x => x.ShouldStop)) return false;

        var listKey  = string.Join("|", r.Decisions.Select(x => $"{x.LayerOrdinal}:{x.ShouldStop}:{x.ReasonTag}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);
        if (!string.Equals(Convert.ToHexString(listHash.Digest), r.DecisionListHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static IdleStopDecision Build(IdleStopLayer layer, bool stop, string reasonTag) =>
        new(layer, (int)layer, layer.ToString(), stop, reasonTag);

    private static byte[] CanonicalJson(IdleStopReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }
}
