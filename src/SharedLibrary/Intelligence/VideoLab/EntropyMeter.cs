using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record EntropyRow(string Symbol, long Count, double Probability);

public sealed record EntropyReport(
    long TotalCount,
    int Cardinality,
    double Entropy,
    double MaxEntropy,
    double Normalized,
    IReadOnlyList<EntropyRow> Distribution,
    string Reason);

public static class EntropyMeter
{
    private const string Ns = "VL.cog.entropy";

    public static EntropyReport Measure(IReadOnlyList<string> symbols)
    {
        if (symbols is null) throw new ArgumentNullException(nameof(symbols));
        if (symbols.Count == 0)
            throw new ArgumentException("At least 1 symbol required.", nameof(symbols));

        // Count frequency preserving first-seen order for stable distribution rows.
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var s in symbols)
        {
            if (string.IsNullOrWhiteSpace(s))
                throw new ArgumentException("Symbol required.", nameof(symbols));
            if (!counts.ContainsKey(s))
            {
                counts[s] = 0;
                order.Add(s);
            }
            counts[s] += 1;
        }

        long total = symbols.Count;
        var rows = new List<EntropyRow>(order.Count);
        double h = 0.0;
        foreach (var sym in order)
        {
            var c = counts[sym];
            var p = (double)c / total;
            // 0 * log2(0) -> 0 by convention; p > 0 always here since sym observed.
            h -= p * Math.Log2(p);
            rows.Add(new EntropyRow(sym, c, p));
        }

        var maxH = order.Count > 1 ? Math.Log2(order.Count) : 0.0;
        var norm = maxH > 0 ? h / maxH : 0.0;

        return new EntropyReport(
            total,
            order.Count,
            h,
            maxH,
            norm,
            rows,
            $"{Ns}: H={h:F4} bits over {order.Count} symbol(s)");
    }
}
