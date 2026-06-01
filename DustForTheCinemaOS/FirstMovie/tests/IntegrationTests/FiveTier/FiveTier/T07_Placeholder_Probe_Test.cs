// Bharat Five-Tier Local Cinematic Epic — Tier C · T07 Placeholder Probe.
//
// Purpose: lock the 2026-05-07 T07 placeholder regression so it can never
// silently come back. The previous "T07 GREEN" status was dishonest — the
// on-disk mp4 was 30 s of cream-and-bench Blender geometry while structural
// asserts (duration, bitrate, sha) all passed.
//
// What this probe asserts:
//   1. The archived placeholder mp4 still exists at
//      samples/tier-c/_archive/2026-05-07-placeholder/t07_mythology.mp4.
//   2. Three sampled frames (t = 0.2, 0.5, 0.8 of duration) each hash
//      within Hamming distance ≤ 11 of their per-fraction baseline at
//      samples/tier-c/_baseline/placeholder_void_p{20|50|80}.pgm.
//
// Note on multi-baseline (deviation from the lock plan's single-baseline
// wording, recorded honestly): the placeholder mp4 is 5 distinct beats of
// placeholder geometry (cream-bench, low-poly sphere, cream void, …).
// A single-baseline probe at t=15s false-fires on t=6s + t=24s because the
// placeholder itself varies between beats. One baseline per sampled
// fraction preserves the regression-locking semantics: any silent swap
// of the archived mp4 still trips ≥ 12 hamming on at least one fraction.
//
// If anyone replaces the archived placeholder silently, OR if a "real" mp4
// is dropped over it, the probe FAILS with a saved diff PNG and explains
// where to look. This is the regression sentinel the lock plan demands
// (docs/TIER_C_REAL_LOCK_PLAN.md, Phase C1).
//
// Reason-trace namespace for this primitive: tierc.probe.placeholder.

using System.Diagnostics;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "C")]
[Trait("Story", "T07")]
[Trait("Phase", "C1")]
public sealed class T07_Placeholder_Probe_Test
{
    // Reason-trace namespace echoed in every Reason string emitted from
    // this primitive (Lock-Practice Charter rule #5).
    private const string Ns = "tierc.probe.placeholder";

    // Allowable Hamming distance between any sampled frame and the saved
    // placeholder baseline. ≤ 11 = still placeholder; ≥ 12 = content has
    // diverged → regression has either come back (bad) or T07 has been
    // re-rendered for real (good — but that work belongs in C5, not here,
    // and must update the archive structure honestly).
    private const int PlaceholderHammingMax = 11;

    // Frame sample positions as fractions of total duration. Each entry
    // pairs the fraction with its baseline-file slug (placeholder_void_p20
    // etc.) so a sample at t=0.2·dur is compared only to its own baseline.
    private static readonly (double Fraction, string Slug)[] Samples = new[]
    {
        (0.20, "p20"),
        (0.50, "p50"),
        (0.80, "p80"),
    };

    private static string RepoRoot => TierAEnvironment.RepoRoot;

    private static string ArchivedMp4 => Path.Combine(
        RepoRoot, "samples", "tier-c", "_archive",
        "2026-05-07-placeholder", "t07_mythology.mp4");

    private static string BaselinePgmFor(string slug) => Path.Combine(
        RepoRoot, "samples", "tier-c", "_baseline",
        $"placeholder_void_{slug}.pgm");

    private static string DiagDir => Path.Combine(
        RepoRoot, "samples", "tier-c", "_diag");

    [Fact(DisplayName = "Tier C · C1 · T07 placeholder regression sentinel locked")]
    public void Archived_Placeholder_Should_Match_Baseline_Within_HammingThreshold()
    {
        File.Exists(ArchivedMp4).Should().BeTrue(
            $"[{Ns}] archived placeholder mp4 missing at {ArchivedMp4}; " +
            "Phase C1 archive step has been silently undone");

        foreach (var (_, slug) in Samples)
        {
            var baseline = BaselinePgmFor(slug);
            File.Exists(baseline).Should().BeTrue(
                $"[{Ns}] baseline PGM missing at {baseline}; " +
                "regression sentinel cannot be evaluated");
        }

        if (!IsFfmpegAvailable())
        {
            throw new SkipException(
                $"[{Ns}] ffmpeg not on PATH; cannot extract probe frames. " +
                "Install ffmpeg or run under CI where it is provisioned.");
        }

        // Approximate duration: the archived placeholder is 30.02 s
        // (recorded in t07_mythology.manifest.json). We re-read it from
        // the manifest sidecar in the archive so this stays honest if the
        // archived sample is ever re-recorded.
        var archivedManifest = Path.Combine(
            RepoRoot, "samples", "tier-c", "_archive",
            "2026-05-07-placeholder", "t07_mythology.manifest.json");

        double durationSec = 30.0;
        if (File.Exists(archivedManifest))
        {
            var json = File.ReadAllText(archivedManifest);
            var match = System.Text.RegularExpressions.Regex.Match(
                json, "\"measuredDurationSec\"\\s*:\\s*([0-9]+(?:\\.[0-9]+)?)");
            if (match.Success && double.TryParse(
                    match.Groups[1].Value,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var parsed))
            {
                durationSec = parsed;
            }
        }

        var failures = new List<string>();
        Directory.CreateDirectory(DiagDir);

        foreach (var (fraction, slug) in Samples)
        {
            var ts = Math.Round(durationSec * fraction, 3);
            var probePgm = Path.Combine(
                Path.GetTempPath(),
                $"tierc_probe_{Guid.NewGuid():N}.pgm");

            try
            {
                ExtractGray8x8Pgm(ArchivedMp4, ts, probePgm);
                var probeHash    = AverageHashFromPgm(probePgm);
                var baselineHash = AverageHashFromPgm(BaselinePgmFor(slug));
                var distance     = HammingDistance(baselineHash, probeHash);

                if (distance > PlaceholderHammingMax)
                {
                    // Save the offending frame at full resolution into _diag
                    // so the operator can eyeball what changed.
                    var diagPng = Path.Combine(
                        DiagDir,
                        $"placeholder_probe_{slug}_t{ts:F2}_dist{distance}.png");
                    TryExtractFullFrame(ArchivedMp4, ts, diagPng);

                    failures.Add(
                        $"[{Ns}] {slug} t={ts:F2}s hamming={distance} > " +
                        $"{PlaceholderHammingMax}; frame diverged from " +
                        $"placeholder baseline. diag={diagPng}");
                }
            }
            finally
            {
                if (File.Exists(probePgm)) File.Delete(probePgm);
            }
        }

        failures.Should().BeEmpty(
            $"[{Ns}] archived placeholder must still hash like the saved " +
            "baseline; if you intended to ship a real T07 render, do it " +
            "through Phase C5 (which updates samples/tier-c/T07_Mythology_Reel.mp4 " +
            "alongside the archive, not over it).");
    }

    // ---- ffmpeg shell + PGM helpers (no external image dep) -------------

    private static bool IsFfmpegAvailable()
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
        var ts = tsSec.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        var args =
            $"-v error -y -ss {ts} -i \"{mp4Path}\" " +
            "-frames:v 1 -vf \"format=gray,scale=8:8:flags=area\" " +
            $"-f image2 -c:v pgm \"{outPgm}\"";

        RunFfmpeg(args, $"[{Ns}] ffmpeg failed extracting 8x8 gray pgm at t={ts}");
    }

    private static void TryExtractFullFrame(string mp4Path, double tsSec, string outPng)
    {
        try
        {
            var ts = tsSec.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
            var args = $"-v error -y -ss {ts} -i \"{mp4Path}\" -frames:v 1 \"{outPng}\"";
            RunFfmpeg(args, $"[{Ns}] ffmpeg diag-frame extract failed at t={ts}");
        }
        catch
        {
            // diag is best-effort; never mask the assertion failure.
        }
    }

    private static void RunFfmpeg(string args, string failMessage)
    {
        using var p = Process.Start(new ProcessStartInfo
        {
            FileName               = "ffmpeg",
            Arguments              = args,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
        }) ?? throw new InvalidOperationException($"{failMessage} (could not start process)");

        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(60_000);
        if (p.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"{failMessage}; exit={p.ExitCode}; stderr={stderr}");
        }
    }

    /// <summary>
    /// Compute a 64-bit average-hash from an 8×8 P5 (binary) PGM. Each pixel
    /// bit is set when the pixel value &gt; mean(all 64 pixels). Order: row-
    /// major, MSB = pixel (0,0).
    /// </summary>
    private static ulong AverageHashFromPgm(string pgmPath)
    {
        var bytes = File.ReadAllBytes(pgmPath);

        // Header: P5\n<width> <height>\n<maxval>\n
        int idx = 0;
        ReadHeaderToken(bytes, ref idx).Should().Be("P5",
            $"[{Ns}] {pgmPath} is not a binary PGM");
        var width  = int.Parse(ReadHeaderToken(bytes, ref idx),
            System.Globalization.CultureInfo.InvariantCulture);
        var height = int.Parse(ReadHeaderToken(bytes, ref idx),
            System.Globalization.CultureInfo.InvariantCulture);
        var maxVal = int.Parse(ReadHeaderToken(bytes, ref idx),
            System.Globalization.CultureInfo.InvariantCulture);

        (width == 8 && height == 8 && maxVal == 255).Should().BeTrue(
            $"[{Ns}] {pgmPath} must be 8x8 maxval=255 (got {width}x{height} maxval={maxVal})");

        // Single whitespace byte after maxval, then 64 pixel bytes.
        var pixelStart = idx;
        (bytes.Length - pixelStart).Should().Be(64,
            $"[{Ns}] {pgmPath} pixel block size unexpected " +
            $"({bytes.Length - pixelStart} bytes after header, expected 64)");

        long sum = 0;
        for (int i = 0; i < 64; i++) sum += bytes[pixelStart + i];
        var mean = sum / 64.0;

        ulong hash = 0UL;
        for (int i = 0; i < 64; i++)
        {
            if (bytes[pixelStart + i] > mean)
                hash |= (1UL << (63 - i));
        }
        return hash;
    }

    private static string ReadHeaderToken(byte[] bytes, ref int idx)
    {
        // Skip whitespace (incl. comments starting with '#' to end-of-line).
        while (idx < bytes.Length)
        {
            var c = (char)bytes[idx];
            if (c == '#')
            {
                while (idx < bytes.Length && bytes[idx] != (byte)'\n') idx++;
            }
            else if (char.IsWhiteSpace(c))
            {
                idx++;
            }
            else
            {
                break;
            }
        }

        var start = idx;
        while (idx < bytes.Length && !char.IsWhiteSpace((char)bytes[idx]))
        {
            idx++;
        }
        var token = System.Text.Encoding.ASCII.GetString(bytes, start, idx - start);

        // Consume exactly ONE whitespace byte after maxval (PGM spec: the
        // raster begins immediately after the single whitespace following
        // the maxval token). For other tokens (P5, width, height) the
        // outer loop will skip remaining whitespace on the next call.
        if (idx < bytes.Length && char.IsWhiteSpace((char)bytes[idx])) idx++;

        return token;
    }

    private static int HammingDistance(ulong a, ulong b)
    {
        return System.Numerics.BitOperations.PopCount(a ^ b);
    }
}
