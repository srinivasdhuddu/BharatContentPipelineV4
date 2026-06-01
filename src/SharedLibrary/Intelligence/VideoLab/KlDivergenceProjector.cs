using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KlObservation(string Symbol, double P, double Q)
{
    public string Symbol { get; } = string.IsNullOrWhiteSpace(Symbol)
        ? throw new ArgumentException("Symbol required.", nameof(Symbol)) : Symbol;
    public double P { get; } = (!double.IsFinite(P) || P < 0)
        ? throw new ArgumentOutOfRangeException(nameof(P), "P must be finite >= 0.") : P;
    public double Q { get; } = (!double.IsFinite(Q) || Q < 0)
        ? throw new ArgumentOutOfRangeException(nameof(Q), "Q must be finite >= 0.") : Q;
}

public sealed record KlRow(string Symbol, double PSmoothed, double QSmoothed, double Contribution);

public sealed record KlDivergenceReport(
    int SymbolCount,
    double Smoothing,
    double Divergence,
    double JsDivergence,
    IReadOnlyList<KlRow> Rows,
    string Reason);

public static class KlDivergenceProjector
{
    private const string Ns = "VL.cog.kl";

    public static KlDivergenceReport Project(
        IReadOnlyList<KlObservation> observations,
        double smoothing = 1e-9)
    {
        if (observations is null) throw new ArgumentNullException(nameof(observations));
        if (observations.Count == 0)
            throw new ArgumentException("At least 1 observation required.", nameof(observations));
        if (!double.IsFinite(smoothing) || smoothing < 0)
            throw new ArgumentOutOfRangeException(nameof(smoothing), "Smoothing must be finite >= 0.");

        var n = observations.Count;
        // Laplace-style smoothing: add `smoothing` mass to each bin then renormalise both.
        var pSum = observations.Sum(o => o.P) + smoothing * n;
        var qSum = observations.Sum(o => o.Q) + smoothing * n;
        if (pSum <= 0 || qSum <= 0)
            throw new ArgumentException("Total mass must be positive after smoothing.", nameof(observations));

        // KL(P||Q) = sum_i p_i * log2(p_i / q_i); JS = 0.5*(KL(P||M) + KL(Q||M)), M = 0.5(P+Q).
        var rows = new List<KlRow>(n);
        double kl = 0.0, klPm = 0.0, klQm = 0.0;
        foreach (var o in observations)
        {
            var p = (o.P + smoothing) / pSum;
            var q = (o.Q + smoothing) / qSum;
            var m = 0.5 * (p + q);
            var contrib = p > 0 ? p * Math.Log2(p / q) : 0.0;
            kl += contrib;
            if (p > 0 && m > 0) klPm += p * Math.Log2(p / m);
            if (q > 0 && m > 0) klQm += q * Math.Log2(q / m);
            rows.Add(new KlRow(o.Symbol, p, q, contrib));
        }

        var js = 0.5 * (klPm + klQm);
        return new KlDivergenceReport(
            n,
            smoothing,
            kl,
            js,
            rows,
            $"{Ns}: KL={kl:F4} bits, JS={js:F4} bits");
    }
}
