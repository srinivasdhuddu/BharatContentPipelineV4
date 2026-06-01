using SharedLibrary.Models.World;
using StyleService.Models;

namespace StyleService.Services;

/// <summary>
/// Scores a candidate asset against a <see cref="StyleProfile"/>.
/// V1 is a deterministic heuristic (tags + palette). The interface is stable —
/// the v2 CLIP-embedding implementation slots in without any caller changes.
/// </summary>
public interface IStyleMatcher
{
    ScoreStyleResponse Score(CandidateAsset candidate, StyleProfilePreset preset);
}

public sealed class HeuristicStyleMatcher : IStyleMatcher
{
    // Weights sum to 1.0. Keep in sync with response "breakdown" fields.
    private const double WTag     = 0.60;
    private const double WPalette = 0.40;

    public ScoreStyleResponse Score(CandidateAsset candidate, StyleProfilePreset preset)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(preset);

        var reasons = new List<string>();

        var tagMatch     = ComputeTagMatch(candidate.Tags, preset.SignatureTags, reasons);
        var paletteMatch = ComputePaletteMatch(candidate.PaletteHex, preset.ReferencePaletteRgb, reasons);

        var combined = (WTag * tagMatch) + (WPalette * paletteMatch);

        return new ScoreStyleResponse
        {
            ProfileId    = preset.Profile.Id,
            StyleMatch   = Math.Round(Clamp01(combined), 4),
            TagMatch     = Math.Round(Clamp01(tagMatch), 4),
            PaletteMatch = Math.Round(Clamp01(paletteMatch), 4),
            Engine       = "heuristic-v1",
            Reasons      = reasons
        };
    }

    // ── Tag matching ────────────────────────────────────────────────────────
    // Jaccard-ish: (signature tags hit) / (signature tag count). Rewards hits
    // without punishing candidates that carry extra unrelated tags.
    private static double ComputeTagMatch(
        IReadOnlyList<string> candidateTags,
        IReadOnlyList<string> signatureTags,
        List<string> reasons)
    {
        if (signatureTags.Count == 0) return 0.5;   // neutral when preset has no tag signature

        var set = new HashSet<string>(candidateTags ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var hits = 0;
        foreach (var t in signatureTags)
            if (set.Contains(t)) hits++;

        var score = (double)hits / signatureTags.Count;
        reasons.Add($"tags: {hits}/{signatureTags.Count} signature hits");
        return score;
    }

    // ── Palette matching ────────────────────────────────────────────────────
    // For each reference color, find the closest candidate color (RGB Euclidean),
    // normalize the distance, and average. 0 distance -> 1.0, worst-case -> 0.0.
    private const double MaxRgbDistance = 441.6729559300637; // sqrt(255^2 * 3)
    private static double ComputePaletteMatch(
        IReadOnlyList<string> candidateHex,
        IReadOnlyList<int> referenceRgb,
        List<string> reasons)
    {
        if (referenceRgb.Count == 0) return 0.5;
        if (candidateHex is null || candidateHex.Count == 0)
        {
            reasons.Add("palette: candidate has no sampled colors");
            return 0.0;
        }

        var cand = candidateHex
            .Select(TryParseHex)
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .ToArray();

        if (cand.Length == 0)
        {
            reasons.Add("palette: candidate palette unparseable");
            return 0.0;
        }

        double sumNormalizedCloseness = 0.0;
        foreach (var r in referenceRgb)
        {
            double best = double.MaxValue;
            foreach (var c in cand)
            {
                var d = RgbDistance(r, c);
                if (d < best) best = d;
            }
            sumNormalizedCloseness += 1.0 - Math.Min(1.0, best / MaxRgbDistance);
        }

        var score = sumNormalizedCloseness / referenceRgb.Count;
        reasons.Add($"palette: avg closeness {score:0.00} over {referenceRgb.Count} reference colors");
        return score;
    }

    private static double RgbDistance(int a, int b)
    {
        var ar = (a >> 16) & 0xFF; var ag = (a >> 8) & 0xFF; var ab = a & 0xFF;
        var br = (b >> 16) & 0xFF; var bg = (b >> 8) & 0xFF; var bb = b & 0xFF;
        var dr = ar - br; var dg = ag - bg; var db = ab - bb;
        return Math.Sqrt((dr * dr) + (dg * dg) + (db * db));
    }

    private static int? TryParseHex(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var s = hex.Trim().TrimStart('#');
        if (s.Length != 6) return null;
        return int.TryParse(s, System.Globalization.NumberStyles.HexNumber,
                            System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
}
