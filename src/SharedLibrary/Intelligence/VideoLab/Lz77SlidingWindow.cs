using System;
using System.Collections.Generic;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public abstract record Lz77Token;
public sealed record Lz77Literal(byte Value) : Lz77Token;
public sealed record Lz77Match(int Distance, int Length) : Lz77Token;

public sealed record Lz77EncodeReport(
    IReadOnlyList<Lz77Token> Tokens,
    int InputLength,
    int LiteralCount,
    int MatchCount,
    string Reason);

public sealed record Lz77DecodeReport(byte[] Output, int OutputLength, string Reason);

/// <summary>LZ77 (Ziv-Lempel 1977) sliding-window encoder/decoder.
/// Produces a token stream of literals and (distance, length) back-references.
/// At each position we look back up to <c>windowSize</c> bytes for the longest
/// match of length in [minMatch, maxMatch]. Decoding copies bytes from the
/// already-decoded output buffer at offset <c>distance</c> for <c>length</c>
/// bytes — runs are permitted (length &gt; distance) and produce repetition.</summary>
public static class Lz77SlidingWindow
{
    private const string Ns = "VL.cog.lz77";

    public static Lz77EncodeReport Encode(
        byte[] input,
        int windowSize = 4096,
        int minMatch = 3,
        int maxMatch = 258)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (windowSize <= 0) throw new ArgumentOutOfRangeException(nameof(windowSize));
        if (minMatch < 2) throw new ArgumentOutOfRangeException(nameof(minMatch));
        if (maxMatch < minMatch) throw new ArgumentOutOfRangeException(nameof(maxMatch));

        var tokens = new List<Lz77Token>();
        int litCount = 0, matchCount = 0;
        int i = 0;
        while (i < input.Length)
        {
            int bestDist = 0, bestLen = 0;
            int windowStart = Math.Max(0, i - windowSize);
            int maxHere = Math.Min(maxMatch, input.Length - i);

            // Naive longest-match search bounded by window size.
            for (int j = windowStart; j < i; j++)
            {
                int len = 0;
                while (len < maxHere && input[j + len] == input[i + len]) len++;
                if (len > bestLen)
                {
                    bestLen = len;
                    bestDist = i - j;
                    if (bestLen == maxHere) break;
                }
            }

            if (bestLen >= minMatch)
            {
                tokens.Add(new Lz77Match(bestDist, bestLen));
                matchCount++;
                i += bestLen;
            }
            else
            {
                tokens.Add(new Lz77Literal(input[i]));
                litCount++;
                i++;
            }
        }

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} encode: in={1}, tokens={2} (lit={3}, match={4}), W={5}",
            Ns, input.Length, tokens.Count, litCount, matchCount, windowSize);
        return new Lz77EncodeReport(tokens, input.Length, litCount, matchCount, reason);
    }

    public static Lz77DecodeReport Decode(IReadOnlyList<Lz77Token> tokens)
    {
        if (tokens is null) throw new ArgumentNullException(nameof(tokens));
        var output = new List<byte>();
        for (int t = 0; t < tokens.Count; t++)
        {
            switch (tokens[t])
            {
                case Lz77Literal lit:
                    output.Add(lit.Value);
                    break;
                case Lz77Match m:
                    if (m.Distance <= 0 || m.Distance > output.Count)
                        throw new ArgumentException(
                            $"token[{t}] invalid distance {m.Distance}", nameof(tokens));
                    if (m.Length <= 0)
                        throw new ArgumentException(
                            $"token[{t}] invalid length {m.Length}", nameof(tokens));
                    int start = output.Count - m.Distance;
                    for (int k = 0; k < m.Length; k++)
                        output.Add(output[start + k]); // run-length style: read advances with writes
                    break;
                default:
                    throw new ArgumentException($"unknown token at [{t}]");
            }
        }
        var arr = output.ToArray();
        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} decode: tokens={1}, out={2}", Ns, tokens.Count, arr.Length);
        return new Lz77DecodeReport(arr, arr.Length, reason);
    }
}
