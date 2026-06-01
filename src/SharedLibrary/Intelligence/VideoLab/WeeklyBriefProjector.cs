// ============================================================================
// WeeklyBriefProjector — Innovation 5.9af
// ============================================================================
// 54TH FUSION. The WEEKLY-BRIEF axis. Given current-week and prior-week
// throughput totals, incident counts, and SLA breach counts, project
// week-over-week deltas and a single overall direction
// (Improving | Steady | Degrading) using a simple majority vote over
// the three signals. Throughput up + incidents down + breaches down ⇒
// improving. Reverse ⇒ degrading. Mixed ⇒ steady.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record WeeklySnapshot(double Throughput, int IncidentCount, int SLABreachCount)
{
    public double Throughput { get; init; } = Throughput >= 0 && !double.IsNaN(Throughput)
        ? Throughput : throw new ArgumentOutOfRangeException(nameof(Throughput));

    public int IncidentCount { get; init; } = IncidentCount >= 0
        ? IncidentCount : throw new ArgumentOutOfRangeException(nameof(IncidentCount));

    public int SLABreachCount { get; init; } = SLABreachCount >= 0
        ? SLABreachCount : throw new ArgumentOutOfRangeException(nameof(SLABreachCount));
}

public enum WeeklyDirection { Degrading, Steady, Improving }

public sealed record WeeklyBrief(
    double ThroughputDelta,
    int IncidentDelta,
    int SLABreachDelta,
    int ImprovingSignals,
    int DegradingSignals,
    WeeklyDirection Direction,
    string Reason);

public static class WeeklyBriefProjector
{
    private const string Ns = "VL.cog.brief";

    public static WeeklyBrief Project(WeeklySnapshot current, WeeklySnapshot prior)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(prior);

        double tDelta = current.Throughput - prior.Throughput;
        int incDelta = current.IncidentCount - prior.IncidentCount;
        int breachDelta = current.SLABreachCount - prior.SLABreachCount;

        int up = 0, down = 0;
        if (tDelta > 0) up++; else if (tDelta < 0) down++;
        if (incDelta < 0) up++; else if (incDelta > 0) down++;
        if (breachDelta < 0) up++; else if (breachDelta > 0) down++;

        WeeklyDirection dir =
            up > down ? WeeklyDirection.Improving :
            down > up ? WeeklyDirection.Degrading :
            WeeklyDirection.Steady;

        return new WeeklyBrief(
            ThroughputDelta: tDelta,
            IncidentDelta: incDelta,
            SLABreachDelta: breachDelta,
            ImprovingSignals: up,
            DegradingSignals: down,
            Direction: dir,
            Reason: $"{Ns}: tΔ={tDelta:0.000}, incΔ={incDelta}, breachΔ={breachDelta}; up={up}, down={down}; dir={dir}.");
    }
}
