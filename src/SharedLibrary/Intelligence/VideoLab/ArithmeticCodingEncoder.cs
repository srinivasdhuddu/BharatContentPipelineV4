using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ArithmeticCodingResult(
    double LowFinal,
    double HighFinal,
    double CodeValue,
    int BitsUsed,
    string Reason);

/// <summary>
/// Range-coding flavour of arithmetic coding (real-interval, single-shot).
/// Given symbol probabilities and a message, narrows [low, high) by
/// cumulative mass at each step. Returns midpoint as code and a bit-length
/// estimate equal to ceil(-log2(width)). For long messages a renormalised
/// integer pipeline is required; this is the textbook real-interval form
/// suitable for analysis and short messages.
/// </summary>
public static class ArithmeticCodingEncoder
{
    private const string Ns = "VL.cog.arith";

    public static ArithmeticCodingResult Encode(int[] message, double[] probabilities)
    {
        if (message is null) throw new ArgumentNullException(nameof(message));
        if (probabilities is null) throw new ArgumentNullException(nameof(probabilities));
        if (probabilities.Length == 0) throw new ArgumentException("probabilities must be non-empty.", nameof(probabilities));
        double sum = 0;
        for (int i = 0; i < probabilities.Length; i++)
        {
            if (!(probabilities[i] >= 0)) throw new ArgumentOutOfRangeException(nameof(probabilities), "non-negative required.");
            sum += probabilities[i];
        }
        if (Math.Abs(sum - 1.0) > 1e-9) throw new ArgumentException("probabilities must sum to 1.", nameof(probabilities));

        var cum = new double[probabilities.Length + 1];
        for (int i = 0; i < probabilities.Length; i++) cum[i + 1] = cum[i] + probabilities[i];

        double low = 0, high = 1;
        for (int t = 0; t < message.Length; t++)
        {
            int s = message[t];
            if (s < 0 || s >= probabilities.Length) throw new ArgumentOutOfRangeException(nameof(message), $"symbol {s} out of range.");
            double width = high - low;
            high = low + width * cum[s + 1];
            low = low + width * cum[s];
        }
        double finalWidth = high - low;
        double code = 0.5 * (low + high);
        int bits = finalWidth > 0 ? (int)Math.Ceiling(-Math.Log2(finalWidth)) : int.MaxValue;
        return new ArithmeticCodingResult(low, high, code, bits, $"{Ns} len={message.Length}, alphabet={probabilities.Length}, bits={bits}");
    }

    public static int[] Decode(double code, int length, double[] probabilities)
    {
        if (probabilities is null) throw new ArgumentNullException(nameof(probabilities));
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        if (!(code >= 0 && code < 1)) throw new ArgumentOutOfRangeException(nameof(code));

        var cum = new double[probabilities.Length + 1];
        for (int i = 0; i < probabilities.Length; i++) cum[i + 1] = cum[i] + probabilities[i];

        var output = new int[length];
        double low = 0, high = 1;
        for (int t = 0; t < length; t++)
        {
            double width = high - low;
            double v = (code - low) / width;
            int s = 0;
            for (int i = 0; i < probabilities.Length; i++) if (v >= cum[i] && v < cum[i + 1]) { s = i; break; }
            output[t] = s;
            high = low + width * cum[s + 1];
            low = low + width * cum[s];
        }
        return output;
    }
}
