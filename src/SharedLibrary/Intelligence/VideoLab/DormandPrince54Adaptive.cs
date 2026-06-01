using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record AdaptiveOdeTrajectory(
    IReadOnlyList<double> Times,
    IReadOnlyList<double[]> States,
    int Accepted,
    int Rejected,
    string Reason);

/// <summary>
/// Dormand-Prince 5(4) embedded Runge-Kutta with adaptive step size.
/// Computes a 5th-order solution and a 4th-order embedded estimate from the
/// same 7 stages (FSAL). Step size uses PI-style update
/// h_new = h * min(5, max(0.2, 0.9 * (tol/err)^(1/5))). On reject the step
/// is repeated with the smaller h. Tolerance is mixed abs+rel:
/// sc_i = absTol + relTol * max(|y_i|, |yNew_i|).
/// </summary>
public static class DormandPrince54Adaptive
{
    private const string Ns = "VL.cog.dp54";

    private const double C2 = 1.0 / 5, C3 = 3.0 / 10, C4 = 4.0 / 5, C5 = 8.0 / 9, C6 = 1.0, C7 = 1.0;

    private const double A21 = 1.0 / 5;
    private const double A31 = 3.0 / 40, A32 = 9.0 / 40;
    private const double A41 = 44.0 / 45, A42 = -56.0 / 15, A43 = 32.0 / 9;
    private const double A51 = 19372.0 / 6561, A52 = -25360.0 / 2187, A53 = 64448.0 / 6561, A54 = -212.0 / 729;
    private const double A61 = 9017.0 / 3168, A62 = -355.0 / 33, A63 = 46732.0 / 5247, A64 = 49.0 / 176, A65 = -5103.0 / 18656;
    private const double A71 = 35.0 / 384, A73 = 500.0 / 1113, A74 = 125.0 / 192, A75 = -2187.0 / 6784, A76 = 11.0 / 84;

    // 5th-order weights (b)
    private const double B1 = 35.0 / 384, B3 = 500.0 / 1113, B4 = 125.0 / 192, B5 = -2187.0 / 6784, B6 = 11.0 / 84;
    // 4th-order weights (b*)
    private const double Bs1 = 5179.0 / 57600, Bs3 = 7571.0 / 16695, Bs4 = 393.0 / 640;
    private const double Bs5 = -92097.0 / 339200, Bs6 = 187.0 / 2100, Bs7 = 1.0 / 40;

    public static AdaptiveOdeTrajectory Solve(
        Func<double, double[], double[]> f,
        double[] y0, double t0, double tEnd,
        double absTol = 1e-8, double relTol = 1e-8, double hInit = 0)
    {
        if (f is null) throw new ArgumentNullException(nameof(f));
        if (y0 is null) throw new ArgumentNullException(nameof(y0));
        if (y0.Length == 0) throw new ArgumentException("y0 must be non-empty.", nameof(y0));
        if (!(tEnd > t0)) throw new ArgumentException("tEnd must exceed t0.");
        if (!(absTol > 0)) throw new ArgumentOutOfRangeException(nameof(absTol));
        if (!(relTol > 0)) throw new ArgumentOutOfRangeException(nameof(relTol));

        int d = y0.Length;
        double t = t0;
        var y = (double[])y0.Clone();
        double h = hInit > 0 ? hInit : (tEnd - t0) / 100.0;

        var ts = new List<double> { t };
        var ys = new List<double[]> { (double[])y.Clone() };
        int accepted = 0, rejected = 0, safety = 0;

        var k1 = f(t, y);
        while (t < tEnd)
        {
            if (t + h > tEnd) h = tEnd - t;
            if (++safety > 1_000_000) break;

            var y2 = Combine(d, y, h, (A21, k1));
            var k2 = f(t + C2 * h, y2);
            var y3 = Combine(d, y, h, (A31, k1), (A32, k2));
            var k3 = f(t + C3 * h, y3);
            var y4 = Combine(d, y, h, (A41, k1), (A42, k2), (A43, k3));
            var k4 = f(t + C4 * h, y4);
            var y5 = Combine(d, y, h, (A51, k1), (A52, k2), (A53, k3), (A54, k4));
            var k5 = f(t + C5 * h, y5);
            var y6 = Combine(d, y, h, (A61, k1), (A62, k2), (A63, k3), (A64, k4), (A65, k5));
            var k6 = f(t + C6 * h, y6);
            var yNew = Combine(d, y, h, (A71, k1), (0, k2), (A73, k3), (A74, k4), (A75, k5), (A76, k6));
            var k7 = f(t + C7 * h, yNew);

            // Error: difference between b and b* (k2 has b=0, b*=0).
            double errSq = 0;
            for (int i = 0; i < d; i++)
            {
                double yi5 = y[i] + h * (B1 * k1[i] + B3 * k3[i] + B4 * k4[i] + B5 * k5[i] + B6 * k6[i]);
                double yi4 = y[i] + h * (Bs1 * k1[i] + Bs3 * k3[i] + Bs4 * k4[i] + Bs5 * k5[i] + Bs6 * k6[i] + Bs7 * k7[i]);
                double sc = absTol + relTol * Math.Max(Math.Abs(y[i]), Math.Abs(yi5));
                double e = (yi5 - yi4) / sc;
                errSq += e * e;
            }
            double err = Math.Sqrt(errSq / d);

            if (err <= 1.0)
            {
                t += h;
                y = yNew;
                k1 = k7; // FSAL
                ts.Add(t);
                ys.Add((double[])y.Clone());
                accepted++;
            }
            else rejected++;

            double factor = err == 0 ? 5.0 : 0.9 * Math.Pow(1.0 / err, 1.0 / 5.0);
            factor = Math.Max(0.2, Math.Min(5.0, factor));
            h *= factor;
        }

        return new AdaptiveOdeTrajectory(ts, ys, accepted, rejected,
            $"{Ns} accepted={accepted}, rejected={rejected}, dim={d}");
    }

    private static double[] Combine(int d, double[] y, double h, params (double a, double[] k)[] ak)
    {
        var r = new double[d];
        for (int i = 0; i < d; i++)
        {
            double s = y[i];
            for (int j = 0; j < ak.Length; j++) s += h * ak[j].a * ak[j].k[i];
            r[i] = s;
        }
        return r;
    }
}
