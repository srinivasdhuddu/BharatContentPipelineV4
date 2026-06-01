// Tier-C · Phase C5 — PlaceholderContentGate.
//
// The master Definition-of-Done for Phase C5/C6/C7 (per
// docs/TIER_C_REAL_LOCK_PLAN.md) demands a perceptual-hash content
// gate of ≥ 12 Hamming distance vs the saved placeholder baseline on
// at least one sampled fraction. ≤ 11 everywhere = still placeholder
// (regression sentinel from Phase C1). ≥ 12 on any fraction = content
// has diverged → either regression has come back (bad — caught by C1
// probe) OR a real render has been produced (good — caught here).
//
// This primitive is the *gate side* of that contract. It wraps ffmpeg
// to extract three 8×8 gray PGM probe frames at t = 0.20, 0.50, 0.80
// of the candidate mp4's reported duration, hashes each via
// PerceptualHash.AverageHashFromPgm, and compares against the saved
// baseline at samples/tier-c/_baseline/placeholder_void_p{20,50,80}.pgm.
//
// Reason-trace namespace: tierc.content.gate.<axis>. Charter rules
// #5 (reason-trace), #7 (pure stateless static class). No side
// effects beyond ffmpeg invocation + temp-file cleanup.
//
// Honest deviation declared (Charter rule #12):
//   * Phase C5 stage-1 (T07 test rewrite to Eevee3D engine) and
//     stage-3 (real Krishna render + archive) require the operator's
//     untracked FiveTier suite to be committed AND a docker stack
//     with GPU access. The agent commits the *gate primitive* + its
//     unit tests so once the operator wires it, the gate result is
//     truthful and can never be regressed silently.

using System.Diagnostics;
using System.Globalization;

namespace IntegrationTests.TierC;

/// <summary>Verdict the gate emits for a single sampled fraction.</summary>
public sealed record FractionVerdict(
    string Slug,
    double Fraction,
    double TimestampSec,
    int HammingDistance,
    bool IsRealVsPlaceholder);

/// <summary>Aggregate verdict across all sampled fractions.</summary>
public sealed record GateVerdict(
    IReadOnlyList<FractionVerdict> Fractions,
    int MaxHammingDistance,
    bool IsRealRender,
    string Reason);

public static class PlaceholderContentGate
{
    /// <summary>Reason-trace namespace echoed in every verdict / throw.</summary>
    public const string Ns = "tierc.content.gate";

    /// <summary>Per master DoD: ≥ this distance on any fraction = real render.</summary>
    public const int RealRenderHammingMin = 12;

    /// <summary>Sampled fractions of total duration + their baseline slug.</summary>
    public static readonly IReadOnlyList<(double Fraction, string Slug)> Samples = new[]
    {
        (0.20, "p20"),
        (0.50, "p50"),
        (0.80, "p80"),
    };

    /// <summary>
    /// Sample <paramref name="mp4Path"/> at the three probe fractions of
    /// <paramref name="durationSec"/>, hash each frame, and compare
    /// against the saved per-fraction placeholder baselines under
    /// <paramref name="baselineDir"/>. Returns an aggregate verdict.
    /// Requires ffmpeg on PATH; throws otherwise (use
    /// <see cref="IsFfmpegAvailable"/> to skip in CI runners without it).
    /// </summary>
    public static GateVerdict Measure(string mp4Path, double durationSec, string baselineDir)
    {
        if (string.IsNullOrWhiteSpace(mp4Path))
            throw new ArgumentException($"[{Ns}.path] mp4 path null or whitespace", nameof(mp4Path));
        if (!File.Exists(mp4Path))
            throw new FileNotFoundException($"[{Ns}.missing] mp4 not found: {mp4Path}", mp4Path);
        if (durationSec <= 0)
            throw new ArgumentOutOfRangeException(nameof(durationSec),
                durationSec, $"[{Ns}.duration] durationSec must be > 0");
        if (!Directory.Exists(baselineDir))
            throw new DirectoryNotFoundException(
                $"[{Ns}.baselineDir] baseline dir not found: {baselineDir}");
        if (!IsFfmpegAvailable())
            throw new InvalidOperationException(
                $"[{Ns}.ffmpeg] ffmpeg not on PATH; cannot extract probe frames");

        var fractions = new List<FractionVerdict>(Samples.Count);
        foreach (var (fraction, slug) in Samples)
        {
            var ts = Math.Round(durationSec * fraction, 3);
            var baselinePgm = Path.Combine(baselineDir, $"placeholder_void_{slug}.pgm");
            if (!File.Exists(baselinePgm))
                throw new FileNotFoundException(
                    $"[{Ns}.baseline] missing baseline PGM for {slug}: {baselinePgm}",
                    baselinePgm);

            var probePgm = Path.Combine(Path.GetTempPath(),
                $"tierc_gate_{slug}_{Guid.NewGuid():N}.pgm");
            try
            {
                ExtractGray8x8Pgm(mp4Path, ts, probePgm);
                var probeHash = PerceptualHash.AverageHashFromPgm(probePgm);
                var baseHash  = PerceptualHash.AverageHashFromPgm(baselinePgm);
                var dist      = PerceptualHash.HammingDistance(probeHash, baseHash);
                fractions.Add(new FractionVerdict(
                    Slug: slug,
                    Fraction: fraction,
                    TimestampSec: ts,
                    HammingDistance: dist,
                    IsRealVsPlaceholder: dist >= RealRenderHammingMin));
            }
            finally
            {
                if (File.Exists(probePgm))
                {
                    try { File.Delete(probePgm); } catch { /* best-effort */ }
                }
            }
        }

        var maxDist = fractions.Max(f => f.HammingDistance);
        var isReal  = fractions.Any(f => f.IsRealVsPlaceholder);
        var reason  = isReal
            ? $"[{Ns}.real] maxHamming={maxDist} >= {RealRenderHammingMin} on at least one fraction"
            : $"[{Ns}.placeholder] maxHamming={maxDist} < {RealRenderHammingMin} on every fraction";

        return new GateVerdict(fractions, maxDist, isReal, reason);
    }

    /// <summary>True if ffmpeg responds to <c>-version</c> with exit 0.</summary>
    public static bool IsFfmpegAvailable()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName               = "ffmpeg",
                Arguments              = "-version",
                RedirectStandardOutput = true,
                RedirectStandardError  = true,
                UseShellExecute        = false,
                CreateNoWindow         = true,
            });
            if (p is null) return false;
            p.WaitForExit(5000);
            return p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static void ExtractGray8x8Pgm(string mp4Path, double tsSec, string outPgm)
    {
        var ts = tsSec.ToString("F3", CultureInfo.InvariantCulture);
        var args =
            $"-v error -y -ss {ts} -i \"{mp4Path}\" " +
            "-frames:v 1 -vf \"format=gray,scale=8:8:flags=area\" " +
            $"-f image2 -c:v pgm \"{outPgm}\"";

        using var p = Process.Start(new ProcessStartInfo
        {
            FileName               = "ffmpeg",
            Arguments              = args,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
        }) ?? throw new InvalidOperationException(
            $"[{Ns}.ffmpegStart] could not start ffmpeg for t={ts}");

        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(60_000);
        if (p.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"[{Ns}.ffmpegExit] ffmpeg exit={p.ExitCode} at t={ts}; stderr={stderr}");
        }
    }
}
