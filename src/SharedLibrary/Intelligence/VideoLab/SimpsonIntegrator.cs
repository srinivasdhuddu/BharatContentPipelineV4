using System;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Composite Simpson's rule numerical integrator.
/// Approximates int_a^b f(x) dx by partitioning [a,b] into n even subintervals
/// of width h = (b-a)/n and applying:
///   S = (h/3) * (f0 + 4*(f1+f3+...+f_{n-1}) + 2*(f2+f4+...+f_{n-2}) + fn).
/// Error is O(h^4) for smooth integrands. Pure projection.
/// </summary>
public static class SimpsonIntegrator
{
    private const string Ns = "VL.cog.simpson";

    public static SimpsonReport Integrate(Func<double, double> f, double a, double b, int subdivisions)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (double.IsNaN(a) || double.IsInfinity(a))
            throw new ArgumentException("a must be finite.", nameof(a));
        if (double.IsNaN(b) || double.IsInfinity(b))
            throw new ArgumentException("b must be finite.", nameof(b));
        if (subdivisions <= 0 || subdivisions % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(subdivisions),
                "subdivisions must be a positive even integer.");

        if (a == b)
            return new SimpsonReport(0.0, subdivisions, 0.0, $"{Ns}: a==b -> integral=0");

        var sign = 1.0;
        if (a > b) { (a, b) = (b, a); sign = -1.0; }

        var h = (b - a) / subdivisions;
        var sum = f(a) + f(b);

        for (var k = 1; k < subdivisions; k++)
        {
            var x = a + k * h;
            var fx = f(x);
            sum += (k % 2 == 1 ? 4.0 : 2.0) * fx;
        }

        var integral = sign * sum * h / 3.0;
        var reason = $"{Ns}: a={a:F6} b={b:F6} n={subdivisions} h={h:F6e} integral={integral:F9}";
        return new SimpsonReport(integral, subdivisions, h, reason);
    }
}

public sealed record SimpsonReport(double Integral, int Subdivisions, double StepSize, string Reason);
