using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ForecastObservation
{
    public double Predicted { get; }
    public double Actual { get; }

    public ForecastObservation(double predicted, double actual)
    {
        if (double.IsNaN(predicted) || double.IsInfinity(predicted))
            throw new ArgumentException("Predicted must be finite.", nameof(predicted));
        if (double.IsNaN(actual) || double.IsInfinity(actual))
            throw new ArgumentException("Actual must be finite.", nameof(actual));
        Predicted = predicted;
        Actual = actual;
    }
}

public sealed record ForecastCalibrationReport(
    int SampleCount,
    double Bias,
    double Mae,
    double Rmse,
    double Scale,
    double Offset,
    double R2,
    string Reason);

public static class ForecastCalibrator
{
    private const string Ns = "VL.cog.calibrate";

    public static ForecastCalibrationReport Calibrate(IEnumerable<ForecastObservation> observations)
    {
        if (observations is null) throw new ArgumentNullException(nameof(observations));
        var list = observations.ToList();
        if (list.Count < 2)
            throw new ArgumentException("At least 2 observations are required.", nameof(observations));

        int n = list.Count;
        double sumP = 0, sumA = 0, sumPP = 0, sumPA = 0;
        double absSum = 0, sqSum = 0, biasSum = 0;
        foreach (var o in list)
        {
            sumP += o.Predicted;
            sumA += o.Actual;
            sumPP += o.Predicted * o.Predicted;
            sumPA += o.Predicted * o.Actual;
            double err = o.Actual - o.Predicted;
            biasSum += err;
            absSum += Math.Abs(err);
            sqSum += err * err;
        }
        double bias = biasSum / n;
        double mae = absSum / n;
        double rmse = Math.Sqrt(sqSum / n);

        double meanP = sumP / n;
        double meanA = sumA / n;
        double denom = sumPP - n * meanP * meanP;
        double scale, offset;
        if (Math.Abs(denom) < 1e-12)
        {
            scale = 1.0;
            offset = meanA - meanP;
        }
        else
        {
            scale = (sumPA - n * meanP * meanA) / denom;
            offset = meanA - scale * meanP;
        }

        double ssTot = 0;
        foreach (var o in list)
        {
            double d = o.Actual - meanA;
            ssTot += d * d;
        }
        double r2 = ssTot < 1e-12 ? 1.0 : 1.0 - sqSum / ssTot;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} bias={2:F6} mae={3:F6} rmse={4:F6} scale={5:F6} offset={6:F6} r2={7:F4}",
            Ns, n, bias, mae, rmse, scale, offset, r2);

        return new ForecastCalibrationReport(n, bias, mae, rmse, scale, offset, r2, reason);
    }
}
