using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ArithmeticCodingReport(
    double Low,
    double High,
    double Midpoint,
    int InputLength,
    string Reason);

/// <summary>
/// Real-valued arithmetic coder: narrow [low, high) by the cumulative probability
/// interval of each input symbol. The final midpoint uniquely identifies the message
/// and approaches the entropy-optimal length -log2(P(message)) bits.
/// Pure projection - frequency table supplied by caller. No bit-stream output.
/// </summary>
public static class ArithmeticCodingProjector
{
    private const string Ns = "VL.cog.arith";

    public static ArithmeticCodingReport Encode(
        IReadOnlyList<char> input,
        IReadOnlyDictionary<char, int> frequencies)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (frequencies is null) throw new ArgumentNullException(nameof(frequencies));
        if (input.Count == 0) throw new ArgumentException("input must be non-empty.", nameof(input));
        if (frequencies.Count == 0) throw new ArgumentException("frequencies must be non-empty.", nameof(frequencies));

        // Build cumulative table by char order (deterministic).
        var ordered = frequencies.OrderBy(kv => kv.Key).ToList();
        foreach (var kv in ordered)
            if (kv.Value <= 0) throw new ArgumentOutOfRangeException(nameof(frequencies), "freq must be > 0.");
        int total = ordered.Sum(kv => kv.Value);
        if (total <= 0) throw new ArgumentException("frequencies must be positive.", nameof(frequencies));

        var loCum = new Dictionary<char, double>();
        var hiCum = new Dictionary<char, double>();
        double acc = 0;
        foreach (var kv in ordered)
        {
            double width = (double)kv.Value / total;
            loCum[kv.Key] = acc;
            acc += width;
            hiCum[kv.Key] = acc;
        }

        double low = 0.0, high = 1.0;
        for (int i = 0; i < input.Count; i++)
        {
            char c = input[i];
            if (!loCum.TryGetValue(c, out var lo))
                throw new ArgumentException($"symbol '{c}' missing from frequencies.", nameof(input));
            double hi = hiCum[c];
            double range = high - low;
            high = low + range * hi;
            low = low + range * lo;
        }

        double mid = 0.5 * (low + high);
        return new ArithmeticCodingReport(low, high, mid, input.Count,
            $"{Ns}: |x|={input.Count}, [low,high)=[{low:R},{high:R}).");
    }
}
