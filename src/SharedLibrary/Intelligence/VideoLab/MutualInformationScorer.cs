using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record JointSample(string X, string Y)
{
    public string X { get; } = string.IsNullOrWhiteSpace(X)
        ? throw new ArgumentException("X required.", nameof(X)) : X;
    public string Y { get; } = string.IsNullOrWhiteSpace(Y)
        ? throw new ArgumentException("Y required.", nameof(Y)) : Y;
}

public sealed record MutualInformationReport(
    int SampleCount,
    int CardinalityX,
    int CardinalityY,
    double Hx,
    double Hy,
    double Hxy,
    double MutualInformation,
    double NormalizedSymmetric,
    string Reason);

public static class MutualInformationScorer
{
    private const string Ns = "VL.cog.mi";

    public static MutualInformationReport Score(IReadOnlyList<JointSample> samples)
    {
        if (samples is null) throw new ArgumentNullException(nameof(samples));
        if (samples.Count == 0)
            throw new ArgumentException("At least 1 sample required.", nameof(samples));

        var n = samples.Count;
        var cx = new Dictionary<string, long>(StringComparer.Ordinal);
        var cy = new Dictionary<string, long>(StringComparer.Ordinal);
        var cxy = new Dictionary<(string, string), long>();
        foreach (var s in samples)
        {
            cx[s.X] = cx.TryGetValue(s.X, out var vx) ? vx + 1 : 1;
            cy[s.Y] = cy.TryGetValue(s.Y, out var vy) ? vy + 1 : 1;
            var key = (s.X, s.Y);
            cxy[key] = cxy.TryGetValue(key, out var vxy) ? vxy + 1 : 1;
        }

        // H(X) = -sum p(x) log p(x); H(Y) similarly; H(X,Y) over joint table.
        // I(X;Y) = H(X) + H(Y) - H(X,Y), equivalent to sum p(x,y) log(p(x,y)/(p(x)p(y))).
        double Entropy(Dictionary<string, long> c)
        {
            double h = 0.0;
            foreach (var v in c.Values)
            {
                var p = (double)v / n;
                if (p > 0) h -= p * Math.Log2(p);
            }
            return h;
        }

        var hx = Entropy(cx);
        var hy = Entropy(cy);
        double hxy = 0.0;
        foreach (var v in cxy.Values)
        {
            var p = (double)v / n;
            if (p > 0) hxy -= p * Math.Log2(p);
        }

        var mi = hx + hy - hxy;
        if (mi < 0) mi = 0; // numeric-floor: MI is non-negative theoretically.
        // Normalised MI (symmetric / IQR-style): 2*I/(H(X)+H(Y)) ∈ [0,1] when H(X)+H(Y) > 0.
        var denom = hx + hy;
        var nmi = denom > 0 ? 2.0 * mi / denom : 0.0;

        return new MutualInformationReport(
            n,
            cx.Count,
            cy.Count,
            hx,
            hy,
            hxy,
            mi,
            nmi,
            $"{Ns}: I(X;Y)={mi:F4} bits, NMI={nmi:F4}");
    }
}
