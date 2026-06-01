// ============================================================================
// CapacityHorizonProjector — Innovation 5.9ah
// ============================================================================
// 56TH FUSION. The CAPACITY-HORIZON axis. Given current demand,
// per-day demand growth (units/day), and a fixed capacity ceiling,
// project the integer day index at which demand first crosses
// capacity:
//   if demand >= capacity        : DaysUntilBreach = 0
//   else if growth <= 0          : DaysUntilBreach = -1 (never)
//   else                         : ceil((capacity - demand) / growth)
//
// Also reports projected demand at the breach point (or after a
// caller-supplied window if no breach).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CapacityState(double CurrentDemand, double DailyGrowth, double Capacity)
{
    public double CurrentDemand { get; init; } = CurrentDemand >= 0 && !double.IsNaN(CurrentDemand)
        ? CurrentDemand : throw new ArgumentOutOfRangeException(nameof(CurrentDemand));

    public double Capacity { get; init; } = Capacity > 0 && !double.IsNaN(Capacity)
        ? Capacity : throw new ArgumentOutOfRangeException(nameof(Capacity));

    public double DailyGrowth { get; init; } = !double.IsNaN(DailyGrowth)
        ? DailyGrowth : throw new ArgumentOutOfRangeException(nameof(DailyGrowth));
}

public sealed record CapacityHorizonReport(
    double CurrentDemand,
    double Capacity,
    double DailyGrowth,
    int DaysUntilBreach,
    bool WillBreach,
    double DemandAtBreach,
    string Reason);

public static class CapacityHorizonProjector
{
    private const string Ns = "VL.cog.capacity";

    public static CapacityHorizonReport Project(CapacityState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        int days;
        bool willBreach;
        double demandAt;

        if (state.CurrentDemand >= state.Capacity)
        {
            days = 0;
            willBreach = true;
            demandAt = state.CurrentDemand;
        }
        else if (state.DailyGrowth <= 0)
        {
            days = -1;
            willBreach = false;
            demandAt = state.CurrentDemand;
        }
        else
        {
            double exact = (state.Capacity - state.CurrentDemand) / state.DailyGrowth;
            days = (int)Math.Ceiling(exact);
            if (days < 1) days = 1;
            willBreach = true;
            demandAt = state.CurrentDemand + state.DailyGrowth * days;
        }

        return new CapacityHorizonReport(
            CurrentDemand: state.CurrentDemand,
            Capacity: state.Capacity,
            DailyGrowth: state.DailyGrowth,
            DaysUntilBreach: days,
            WillBreach: willBreach,
            DemandAtBreach: demandAt,
            Reason: $"{Ns}: demand={state.CurrentDemand:0.000}, growth={state.DailyGrowth:0.000}/d, capacity={state.Capacity:0.000}; days={days}, willBreach={willBreach}.");
    }
}
