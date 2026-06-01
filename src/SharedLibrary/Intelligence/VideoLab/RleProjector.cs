using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RleRun(char Symbol, int Length);

public sealed record RleReport(
    IReadOnlyList<RleRun> Runs,
    int InputLength,
    int OutputSymbols,
    double CompressionRatio,
    string Reason);

/// <summary>
/// Run-length encoding: collapse consecutive equal symbols into (symbol, length) pairs.
/// Compression ratio = input_length / output_symbol_count where output is counted
/// as 2 ints per run. Round-trip lossless. Pure projection, no I/O.
/// </summary>
public static class RleProjector
{
    private const string Ns = "VL.cog.rle";

    public static RleReport Encode(string input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (input.Length == 0)
            return new RleReport(Array.Empty<RleRun>(), 0, 0, 0.0, $"{Ns}: empty input.");

        var runs = new List<RleRun>();
        char current = input[0];
        int len = 1;
        for (int i = 1; i < input.Length; i++)
        {
            if (input[i] == current) { len++; }
            else { runs.Add(new RleRun(current, len)); current = input[i]; len = 1; }
        }
        runs.Add(new RleRun(current, len));

        // 2 numbers per run (symbol slot + length slot).
        int output = runs.Count * 2;
        double ratio = output == 0 ? 0.0 : (double)input.Length / output;
        return new RleReport(runs, input.Length, output, ratio,
            $"{Ns}: |x|={input.Length}, runs={runs.Count}, ratio={ratio:R}.");
    }

    public static string Decode(IReadOnlyList<RleRun> runs)
    {
        if (runs is null) throw new ArgumentNullException(nameof(runs));
        var sb = new System.Text.StringBuilder();
        foreach (var r in runs)
        {
            if (r.Length <= 0) throw new ArgumentOutOfRangeException(nameof(runs), "Length must be > 0.");
            sb.Append(r.Symbol, r.Length);
        }
        return sb.ToString();
    }
}
