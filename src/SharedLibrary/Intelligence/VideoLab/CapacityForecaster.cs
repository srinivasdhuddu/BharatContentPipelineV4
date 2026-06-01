using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CapacityObservation
{
    public double T { get; }
    public double Demand { get; }

    public CapacityObservation(double t, double demand)
    {
        if (double.IsNaN(t) || double.IsInfinity(t))
            throw new ArgumentException("T must be finite.", nameof(t));
        if (double.IsNaN(demand) || double.IsInfinity(demand) || demand < 0)
            throw new ArgumentOutOfRangeException(nameof(demand), "Demand must be finite and non-negative.");
        T = t;
        Demand = demand;
    }
}

public sealed record CapacityForecastPoint(double T, double Projected, double Capped, bool Saturated);

public sealed record CapacityForecastReport(
    int ObservationCount,
    double Slope,
    double Intercept,
    double Cap,
    int SaturatedCount,
    double FirstSaturationT,
    IReadOnlyList<CapacityForecastPoint> Points,
    string Reason);

public static class CapacityForecaster
{
    private const string Ns = "VL.cog.capacity";

    public static CapacityForecastReport Forecast(
        IEnumerable<CapacityObservation> observations,
        IEnumerable<double> horizon,
        double cap)
    {
        if (observations is null) throw new ArgumentNullException(nameof(observations));
        if (horizon is null) throw new ArgumentNullException(nameof(horizon));
        if (double.IsNaN(cap) || double.IsInfinity(cap) || cap <= 0)
            throw new ArgumentOutOfRangeException(nameof(cap), "Cap must be finite and positive.");

        var obs = observations.ToList();
        if (obs.Count < 2)
            throw new ArgumentException("At least 2 observations are required.", nameof(observations));

        int n = obs.Count;
        double sx = 0, sy = 0, sxx = 0, sxy = 0;
        for (int i = 0; i < n; i++)
        {
            sx += obs[i].T;
            sy += obs[i].Demand;
            sxx += obs[i].T * obs[i].T;
            sxy += obs[i].T * obs[i].Demand;
        }
        double denom = n * sxx - sx * sx;
        if (Math.Abs(denom) < 1e-12)
            throw new ArgumentException("Observation T values must vary.", nameof(observations));

        double slope = (n * sxy - sx * sy) / denom;
        double intercept = (sy - slope * sx) / n;

        var points = new List<CapacityForecastPoint>();
        int satCount = 0;
        double firstSatT = double.NaN;
        foreach (var t in horizon)
        {
            if (double.IsNaN(t) || double.IsInfinity(t))
                throw new ArgumentException("Horizon values must be finite.", nameof(horizon));
            double proj = intercept + slope * t;
            if (proj < 0) proj = 0;
            bool sat = proj >= cap;
            double capped = sat ? cap : proj;
            if (sat)
            {
                if (satCount == 0) firstSatT = t;
                satCount++;
            }
            points.Add(new CapacityForecastPoint(t, proj, capped, sat));
        }

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} slope={2:F6} intercept={3:F6} cap={4:F3} sat={5}/{6} firstSatT={7}",
            Ns, n, slope, intercept, cap, satCount, points.Count,
            double.IsNaN(firstSatT) ? "none" : firstSatT.ToString("F3", CultureInfo.InvariantCulture));

        return new CapacityForecastReport(n, slope, intercept, cap, satCount, firstSatT, points, reason);
    }
}
