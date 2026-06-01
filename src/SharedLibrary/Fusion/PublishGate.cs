using System;
using System.Globalization;

namespace SharedLibrary.Fusion;

/// <summary>
/// LEVEL3 Phase 14.1 — proposal-only hold signal emitted by the
/// cognitive layer before the deterministic publish step. The signal
/// is RECORDED on the flow report and propagated through the response,
/// but it never auto-vetoes the saga: the deterministic safety predicate
/// remains the verdict per the Level-3 inviolable contract.
/// </summary>
public sealed record PublishHold(
    double OutcomeScore,
    double RetentionArea,
    int    DropOffCount,
    bool   ProposeHold,
    string Reason)
{
    public static readonly PublishHold Frozen =
        new(double.NaN, double.NaN, 0, false, "VL.fuse.publish.frozen");
}

public static class PublishGate
{
    private const string Ns = "VL.fuse.publish";

    /// <summary>Below this top-1 outcome score, the gate proposes hold.</summary>
    public const double LowOutcomeThreshold = 0.30;

    /// <summary>Below this curve area, the gate proposes hold.</summary>
    public const double LowRetentionThreshold = 0.20;

    /// <summary>At or above this drop-off count, the gate proposes hold.</summary>
    public const int HighDropOffThreshold = 3;

    /// <summary>
    /// Pure evaluator. Non-finite inputs collapse to the frozen reason
    /// (mirrors how <c>CILBus</c> surfaces a frozen prediction).
    /// </summary>
    public static PublishHold Evaluate(double outcomeScore, double retentionArea, int dropOffCount)
    {
        if (!double.IsFinite(outcomeScore) || !double.IsFinite(retentionArea))
            return PublishHold.Frozen;

        // Thresholds are checked in priority order so the reason string is
        // deterministic even when more than one trigger fires.
        if (outcomeScore < LowOutcomeThreshold)
        {
            return new PublishHold(
                OutcomeScore:  outcomeScore,
                RetentionArea: retentionArea,
                DropOffCount:  dropOffCount,
                ProposeHold:   true,
                Reason:        $"{Ns}.low-outcome score={outcomeScore.ToString("0.000", CultureInfo.InvariantCulture)} thresh={LowOutcomeThreshold.ToString("0.000", CultureInfo.InvariantCulture)}");
        }
        if (retentionArea < LowRetentionThreshold)
        {
            return new PublishHold(
                OutcomeScore:  outcomeScore,
                RetentionArea: retentionArea,
                DropOffCount:  dropOffCount,
                ProposeHold:   true,
                Reason:        $"{Ns}.low-retention area={retentionArea.ToString("0.000", CultureInfo.InvariantCulture)} thresh={LowRetentionThreshold.ToString("0.000", CultureInfo.InvariantCulture)}");
        }
        if (dropOffCount >= HighDropOffThreshold)
        {
            return new PublishHold(
                OutcomeScore:  outcomeScore,
                RetentionArea: retentionArea,
                DropOffCount:  dropOffCount,
                ProposeHold:   true,
                Reason:        $"{Ns}.high-dropoff count={dropOffCount} thresh={HighDropOffThreshold}");
        }
        return new PublishHold(
            OutcomeScore:  outcomeScore,
            RetentionArea: retentionArea,
            DropOffCount:  dropOffCount,
            ProposeHold:   false,
            Reason:        $"{Ns}.allow score={outcomeScore.ToString("0.000", CultureInfo.InvariantCulture)} area={retentionArea.ToString("0.000", CultureInfo.InvariantCulture)}");
    }
}
