using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public abstract record LzssToken;
public sealed record LzssLiteral(char Symbol) : LzssToken;
public sealed record LzssMatch(int Distance, int Length) : LzssToken;

public sealed record LzssReport(
    IReadOnlyList<LzssToken> Tokens,
    int InputLength,
    int LiteralCount,
    int MatchCount,
    string Reason);

/// <summary>
/// LZSS (Lempel-Ziv-Storer-Szymanski) compressor: at each position try to find
/// the longest match of length &gt;= MinMatch in the sliding window of size WindowSize;
/// emit (distance, length) if such a match exists, else a literal.
/// Round-trip lossless. Greedy parsing.
/// </summary>
public static class LzssDictionaryProjector
{
    private const string Ns = "VL.cog.lzss";

    public static LzssReport Encode(string input, int windowSize = 64, int minMatch = 3, int maxMatch = 16)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (windowSize < 1) throw new ArgumentOutOfRangeException(nameof(windowSize));
        if (minMatch < 2) throw new ArgumentOutOfRangeException(nameof(minMatch));
        if (maxMatch < minMatch) throw new ArgumentOutOfRangeException(nameof(maxMatch));

        var tokens = new List<LzssToken>();
        int literals = 0, matches = 0;
        int i = 0;

        while (i < input.Length)
        {
            int bestLen = 0, bestDist = 0;
            int windowStart = Math.Max(0, i - windowSize);

            for (int j = windowStart; j < i; j++)
            {
                int len = 0;
                while (len < maxMatch
                    && i + len < input.Length
                    && input[j + len] == input[i + len])
                {
                    len++;
                    // Allow overlap (j + len may exceed i): proceed; the match references the past.
                }
                if (len > bestLen) { bestLen = len; bestDist = i - j; }
            }

            if (bestLen >= minMatch)
            {
                tokens.Add(new LzssMatch(bestDist, bestLen));
                matches++;
                i += bestLen;
            }
            else
            {
                tokens.Add(new LzssLiteral(input[i]));
                literals++;
                i++;
            }
        }

        return new LzssReport(tokens, input.Length, literals, matches,
            $"{Ns}: |x|={input.Length}, lits={literals}, matches={matches}.");
    }

    public static string Decode(IReadOnlyList<LzssToken> tokens)
    {
        if (tokens is null) throw new ArgumentNullException(nameof(tokens));
        var sb = new System.Text.StringBuilder();
        foreach (var t in tokens)
        {
            switch (t)
            {
                case LzssLiteral lit:
                    sb.Append(lit.Symbol);
                    break;
                case LzssMatch m:
                    if (m.Distance <= 0 || m.Distance > sb.Length)
                        throw new ArgumentOutOfRangeException(nameof(tokens), "Distance out of range.");
                    if (m.Length <= 0)
                        throw new ArgumentOutOfRangeException(nameof(tokens), "Length must be > 0.");
                    int start = sb.Length - m.Distance;
                    for (int k = 0; k < m.Length; k++) sb.Append(sb[start + k]);
                    break;
                default:
                    throw new ArgumentException("unknown token type.", nameof(tokens));
            }
        }
        return sb.ToString();
    }
}
