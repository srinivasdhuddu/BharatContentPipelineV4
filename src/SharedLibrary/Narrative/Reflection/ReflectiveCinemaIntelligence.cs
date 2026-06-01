// RCOS-L5.5 (KAN-366) — Reflective Cinema Intelligence implementation.
//
// Pure stateless static analyzer over a sealed MultiPassCompileResult.
// See IReflectiveCinemaIntelligence for the axis contract and verdict
// thresholds. The implementation is deterministic: given the same
// MultiPassCompileResult + threshold, it returns a byte-identical
// ReflectionReport.
//
// Reason-trace namespace: cinema.rcos.reflect.<axis>

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SharedLibrary.Narrative.Compiler;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Reflection;

public sealed class ReflectiveCinemaIntelligence : IReflectiveCinemaIntelligence
{
    private const string Ns = "cinema.rcos.reflect";

    // The fixed v1 max-per-axis. Total = 4 * 25 = 100.
    private const int MaxPerAxis = 25;

    // Emotions that count as "high-intensity" for the climax axis. Kept
    // intentionally narrow + lower-cased; SceneIntel.Emotion + Beat.Emotion
    // are normalized to lower-case by IBeatFactory.
    private static readonly HashSet<string> ClimaxEmotions = new(StringComparer.OrdinalIgnoreCase)
    {
        "anger", "grief", "fear", "awe", "joy", "reverent", "climactic",
        "surprise", "triumph", "despair", "rage", "ecstasy",
    };

    public static readonly ReflectiveCinemaIntelligence Instance = new();

    public ReflectionReport Reflect(MultiPassCompileResult result, int threshold)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (threshold < 0 || threshold > 100)
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold,
                $"{Ns}: threshold must be in [0,100]");
        if (result.Beats.Count == 0)
            throw new ArgumentException($"{Ns}: result has 0 beats", nameof(result));

        var findings = new List<ReflectionFinding>(4)
        {
            EmotionHonesty(result.Beats),
            Pacing(result.Beats),
            Climax(result.Beats),
            CharacterContinuity(result.Beats),
        };

        int total = findings.Sum(f => f.Score);
        string verdict = total >= 75 ? "pass" : (total >= threshold ? "warn" : "fail");
        bool renderAllowed = total >= threshold;

        return new ReflectionReport(
            JobId: result.JobId,
            PlanId: result.PlanId,
            SceneId: result.SceneId,
            Seed: result.Seed,
            TotalScore: total,
            Threshold: threshold,
            Verdict: verdict,
            RenderAllowed: renderAllowed,
            Findings: findings);
    }

    // ------------------------------------------------------------------
    // Axis 1 — emotion honesty.
    //
    // Counts distinct lower-cased emotions across all beats.
    //   1 unique  → 0/25  (dead flat — emotional dishonesty)
    //   2 unique  → 12/25 (minimal contrast)
    //   3 unique  → 20/25 (good range)
    //   ≥4 unique → 25/25 (full credit)
    // ------------------------------------------------------------------
    private static ReflectionFinding EmotionHonesty(IReadOnlyList<Beat> beats)
    {
        var distinct = beats
            .Select(b => (b.Emotion ?? string.Empty).Trim().ToLowerInvariant())
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Count();

        int score = distinct switch
        {
            <= 1 => 0,
            2    => 12,
            3    => 20,
            _    => 25,
        };
        string severity = SeverityFor(score);
        string reason = string.Create(CultureInfo.InvariantCulture,
            $"{Ns}.emotion: {distinct} distinct emotion(s) across {beats.Count} beat(s)");
        return new ReflectionFinding("emotion-honesty", score, MaxPerAxis, severity, reason);
    }

    // ------------------------------------------------------------------
    // Axis 2 — pacing.
    //
    // Coefficient of variation (stddev / mean) of beat durations.
    //   cv ≥ 0.40 → 25/25 (rich pacing)
    //   cv ≥ 0.20 → 18/25
    //   cv ≥ 0.10 → 10/25
    //   cv <  0.10 → 0/25 (pacing collapse — all beats same length)
    // Single-beat scenes default to 0/25 (no pacing to evaluate).
    // ------------------------------------------------------------------
    private static ReflectionFinding Pacing(IReadOnlyList<Beat> beats)
    {
        int score;
        double cv = 0.0;
        if (beats.Count <= 1)
        {
            score = 0;
        }
        else
        {
            double mean = beats.Average(b => b.DurationSeconds);
            if (mean <= 0)
            {
                score = 0;
            }
            else
            {
                double variance = beats.Sum(b => (b.DurationSeconds - mean) * (b.DurationSeconds - mean)) / beats.Count;
                double stddev = Math.Sqrt(variance);
                cv = stddev / mean;
                score = cv switch
                {
                    >= 0.40 => 25,
                    >= 0.20 => 18,
                    >= 0.10 => 10,
                    _       => 0,
                };
            }
        }
        string severity = SeverityFor(score);
        string reason = string.Create(CultureInfo.InvariantCulture,
            $"{Ns}.pacing: coefficient-of-variation = {cv:F3} over {beats.Count} beat(s)");
        return new ReflectionFinding("pacing", score, MaxPerAxis, severity, reason);
    }

    // ------------------------------------------------------------------
    // Axis 3 — climax.
    //
    // Examines the last third of beats (by order) and asks: does at least
    // one of them carry a high-intensity emotion (anger/grief/awe/etc.)?
    // Also bonuses if the longest-duration beat sits in the last 50%.
    //   tail has climax-emotion AND longest-beat in last half → 25/25
    //   tail has climax-emotion only                          → 18/25
    //   longest-beat in last half only                        → 10/25
    //   neither                                               → 0/25  (weak climax)
    // ------------------------------------------------------------------
    private static ReflectionFinding Climax(IReadOnlyList<Beat> beats)
    {
        int n = beats.Count;
        int tailStart = (int)Math.Floor(n * 2.0 / 3.0); // last 1/3, rounded down
        if (tailStart >= n) tailStart = n - 1;
        bool tailHasClimaxEmotion = false;
        for (int i = tailStart; i < n; i++)
        {
            var e = (beats[i].Emotion ?? string.Empty).Trim();
            if (ClimaxEmotions.Contains(e))
            {
                tailHasClimaxEmotion = true;
                break;
            }
        }

        int longestIdx = 0;
        int longest = beats[0].DurationSeconds;
        for (int i = 1; i < n; i++)
        {
            if (beats[i].DurationSeconds > longest)
            {
                longest = beats[i].DurationSeconds;
                longestIdx = i;
            }
        }
        bool longestInLastHalf = longestIdx >= n / 2;

        int score = (tailHasClimaxEmotion, longestInLastHalf) switch
        {
            (true,  true)  => 25,
            (true,  false) => 18,
            (false, true)  => 10,
            (false, false) => 0,
        };
        string severity = SeverityFor(score);
        string reason = string.Create(CultureInfo.InvariantCulture,
            $"{Ns}.climax: tailClimaxEmotion={tailHasClimaxEmotion}, longestBeatIdx={longestIdx}/{n - 1}, longestInLastHalf={longestInLastHalf}");
        return new ReflectionFinding("climax", score, MaxPerAxis, severity, reason);
    }

    // ------------------------------------------------------------------
    // Axis 4 — character continuity.
    //
    // Every distinct character id that appears in ANY beat must appear in
    // ≥1 beat. We measure: of all unique character ids declared across
    // the beat set, what fraction appear in ≥2 beats (continuity check).
    // Note: input is the already-compiled beats — we cannot see the
    // original SceneIntel.Characters list here, so we operate purely on
    // the beat-declared roster. This is the truthful, replay-safe view.
    //   ratio == 1.0 → 25/25  (every character recurs)
    //   ≥ 0.66       → 18/25
    //   ≥ 0.33       → 10/25
    //   < 0.33       → 0/25   (symbolic inconsistency — characters appear once and vanish)
    // Single-character scenes default to 25/25 (no continuity to fail).
    // ------------------------------------------------------------------
    private static ReflectionFinding CharacterContinuity(IReadOnlyList<Beat> beats)
    {
        var perCharCount = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var b in beats)
        {
            foreach (var c in b.CharacterIds ?? Array.Empty<string>())
            {
                var key = c?.Trim() ?? string.Empty;
                if (key.Length == 0) continue;
                perCharCount[key] = perCharCount.TryGetValue(key, out var v) ? v + 1 : 1;
            }
        }
        int total = perCharCount.Count;
        int score;
        double ratio = 0.0;
        if (total == 0)
        {
            // No characters at all — could be pure establishing/transition.
            // Not a symbolic-inconsistency signal; award full credit.
            score = 25;
        }
        else if (total == 1)
        {
            score = 25;
            ratio = 1.0;
        }
        else
        {
            int recurring = perCharCount.Count(kv => kv.Value >= 2);
            ratio = (double)recurring / total;
            score = ratio switch
            {
                >= 1.0  => 25,
                >= 0.66 => 18,
                >= 0.33 => 10,
                _       => 0,
            };
        }
        string severity = SeverityFor(score);
        string reason = string.Create(CultureInfo.InvariantCulture,
            $"{Ns}.character: {total} distinct character(s), recurring-ratio={ratio:F2}");
        return new ReflectionFinding("character-continuity", score, MaxPerAxis, severity, reason);
    }

    private static string SeverityFor(int score)
    {
        // 25 max → ok ≥ 20, warn ≥ 10, else fail.
        if (score >= 20) return "ok";
        if (score >= 10) return "warn";
        return "fail";
    }
}
