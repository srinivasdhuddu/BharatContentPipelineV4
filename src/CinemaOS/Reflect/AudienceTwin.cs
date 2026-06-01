// Bharat Master P0k — Pillar Reflect · AudienceTwin pure-static.
//
// Brother's "Audience Subconscious Twin" — a defensible, pure
// algebraic projection of how a frozen ideal viewer would *feel*
// the current emotional field, before any model, before any SaaS.
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.reflect.twin" echoed in every reason (charter #5).
//
// HONEST SCOPE (charter rule #12): this is the *projection* layer
// only. Real audience-response models (EEG / eye-tracking / dwell
// regression) belong in a later epic. The twin is good enough to
// surface emotional discontinuity and tension-payoff mismatch —
// brother's Day-1 reflective need.

using System.Collections.Immutable;
using CinemaOS.Field;

namespace CinemaOS.Reflect;

/// <summary>
/// Pillar Reflect · pure-static Audience Subconscious Twin projector.
/// </summary>
public static class AudienceTwin
{
    private const string Ns = "cinema.reflect.twin";

    /// <summary>
    /// Project (Valence, Arousal, PredictedResonance) from one field.
    /// <list type="bullet">
    /// <item><b>Valence</b> = mean over cells of
    ///   (Hope + Joy + Calm + Wonder) − (Fear + Grief + Anger + Tension),
    ///   clamped to [-1, 1].</item>
    /// <item><b>Arousal</b> = mean over cells of
    ///   (Anger + Fear + Joy + Tension), clamped to [0, 1].</item>
    /// <item><b>PredictedResonance</b> = clamp01(|Valence| · Arousal).</item>
    /// </list>
    /// Empty field → zeros.
    /// </summary>
    public static AudienceTwinProjection Project(EmotionalField field)
    {
        var n = field.Cells.Length;
        if (n == 0)
        {
            return new AudienceTwinProjection(
                Valence: 0.0, Arousal: 0.0, PredictedResonance: 0.0,
                Reason: $"{Ns}.project.empty");
        }

        var valSum = 0.0;
        var aroSum = 0.0;
        for (var i = 0; i < n; i++)
        {
            var ch = field.Cells[i].Channels;
            var pos =
                ch[(int)FieldAxis.Hope] +
                ch[(int)FieldAxis.Joy] +
                ch[(int)FieldAxis.Calm] +
                ch[(int)FieldAxis.Wonder];
            var neg =
                ch[(int)FieldAxis.Fear] +
                ch[(int)FieldAxis.Grief] +
                ch[(int)FieldAxis.Anger] +
                ch[(int)FieldAxis.Tension];
            valSum += pos - neg;

            aroSum +=
                ch[(int)FieldAxis.Anger] +
                ch[(int)FieldAxis.Fear] +
                ch[(int)FieldAxis.Joy] +
                ch[(int)FieldAxis.Tension];
        }

        var valence = Clamp(valSum / n, -1.0, 1.0);
        var arousal = Clamp01(aroSum / n);
        var resonance = Clamp01(Math.Abs(valence) * arousal);

        return new AudienceTwinProjection(
            Valence: valence,
            Arousal: arousal,
            PredictedResonance: resonance,
            Reason:
                $"{Ns}.project.val={valence:F4}.aro={arousal:F4}." +
                $"res={resonance:F4}.cells={n}");
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : (v > hi ? hi : v);

    private static double Clamp01(double v) =>
        v < 0 ? 0 : (v > 1 ? 1 : v);
}
