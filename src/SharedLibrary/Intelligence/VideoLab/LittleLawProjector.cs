using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LittleLawReport(
    double ArrivalRate,
    double MeanResidenceTime,
    double ObservedConcurrency,
    double PredictedConcurrency,
    double AbsoluteError,
    double RelativeError,
    bool Consistent,
    string Reason);

public static class LittleLawProjector
{
    private const string Ns = "VL.cog.little";

    /// <summary>
    /// Verifies Little's Law L = lambda * W:
    ///   L = mean number of items in the system
    ///   lambda = arrival rate
    ///   W = mean residence time per item
    /// Reports relative discrepancy and an "consistent" flag against a tolerance.
    /// </summary>
    public static LittleLawReport Project(
        double arrivalRate,
        double meanResidenceTime,
        double observedConcurrency,
        double tolerance = 0.05)
    {
        if (!double.IsFinite(arrivalRate) || arrivalRate < 0)
            throw new ArgumentOutOfRangeException(nameof(arrivalRate), "arrivalRate must be finite >= 0.");
        if (!double.IsFinite(meanResidenceTime) || meanResidenceTime < 0)
            throw new ArgumentOutOfRangeException(nameof(meanResidenceTime), "meanResidenceTime must be finite >= 0.");
        if (!double.IsFinite(observedConcurrency) || observedConcurrency < 0)
            throw new ArgumentOutOfRangeException(nameof(observedConcurrency), "observedConcurrency must be finite >= 0.");
        if (!double.IsFinite(tolerance) || tolerance < 0 || tolerance > 1)
            throw new ArgumentOutOfRangeException(nameof(tolerance), "tolerance must be in [0,1].");

        var predicted = arrivalRate * meanResidenceTime;
        var abs = Math.Abs(observedConcurrency - predicted);
        // Relative error vs predicted; if predicted=0 we fall back to observed magnitude
        // so a non-zero observation against a zero prediction registers as "inconsistent".
        var denom = predicted > 0 ? predicted : Math.Max(observedConcurrency, 1e-12);
        var rel = abs / denom;
        var consistent = rel <= tolerance;

        return new LittleLawReport(
            arrivalRate,
            meanResidenceTime,
            observedConcurrency,
            predicted,
            abs,
            rel,
            consistent,
            $"{Ns}: predicted={predicted:F4}, observed={observedConcurrency:F4}, rel={rel:F4}");
    }
}
