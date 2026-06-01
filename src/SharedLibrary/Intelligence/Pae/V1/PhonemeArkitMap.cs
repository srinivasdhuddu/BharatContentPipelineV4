// Bharat Cinema OS - Phase D2 - PhonemeArkitMap.
//
// Deterministic pure-static weighted map taking each of the 12
// existing visemes + 8 existing emotions (HumanoidShapeKeyCatalog)
// to a weighted dictionary over the 52 ARKit ARFaceAnchor
// blendshape channels (ArkitBlendshapeCatalog).
//
// Why this layer exists: PhonemeAligner produces a stream tagged
// by viseme name (e.g. "viseme.o" for /oʊ/). The Blender humanoid
// face-rig is now driven by 52 ARKit channels (D1). This map is
// the deterministic bridge: it tells the D3 keyframe emitter
// EXACTLY which ARKit channels to drive, with what weight, for
// each phoneme symbol.
//
// Determinism contract: pure-static, side-effect-free; identical
// weights byte-for-byte across machines; the CanonicalHash Blake2b
// is computed once over the entire (viseme + emotion) table and
// pinned by the D2 lock gate.
//
// Reason-trace Ns = "rcos.pae.phoneme-arkit".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

public static class PhonemeArkitMap
{
    public const string Schema = "rcos.pae.phoneme-arkit.v1";
    public const string Ns     = "rcos.pae.phoneme-arkit";

    // ─── Viseme → weighted ARKit channels ────────────────────────
    //
    // Each entry maps a Preston-Blair/Rhubarb viseme to a small set
    // of ARKit channels. Weights ∈ [0,1]. Empty dict means "neutral"
    // (rest).
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> VisemeTable
        = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal)
        {
            ["viseme.rest"] = Frozen(),
            ["viseme.ai"]   = Frozen(("jawOpen", 0.65), ("mouthStretchLeft", 0.20), ("mouthStretchRight", 0.20)),
            ["viseme.e"]    = Frozen(("jawOpen", 0.35), ("mouthStretchLeft", 0.30), ("mouthStretchRight", 0.30)),
            ["viseme.i"]    = Frozen(("jawOpen", 0.15), ("mouthSmileLeft", 0.40), ("mouthSmileRight", 0.40)),
            ["viseme.o"]    = Frozen(("jawOpen", 0.40), ("mouthFunnel", 0.55), ("mouthPucker", 0.30)),
            ["viseme.u"]    = Frozen(("jawOpen", 0.20), ("mouthPucker", 0.70), ("mouthFunnel", 0.25)),
            ["viseme.m"]    = Frozen(("mouthClose", 0.85), ("mouthPressLeft", 0.40), ("mouthPressRight", 0.40)),
            ["viseme.b"]    = Frozen(("mouthClose", 0.70), ("mouthPressLeft", 0.30), ("mouthPressRight", 0.30)),
            ["viseme.f"]    = Frozen(("mouthLowerDownLeft", 0.45), ("mouthLowerDownRight", 0.45), ("jawOpen", 0.10)),
            ["viseme.l"]    = Frozen(("jawOpen", 0.30), ("tongueOut", 0.20), ("mouthUpperUpLeft", 0.10), ("mouthUpperUpRight", 0.10)),
            ["viseme.t"]    = Frozen(("jawOpen", 0.25), ("mouthStretchLeft", 0.10), ("mouthStretchRight", 0.10)),
            ["viseme.ch"]   = Frozen(("jawOpen", 0.30), ("mouthPucker", 0.35), ("mouthFunnel", 0.25)),
        };

    // ─── Emotion → weighted ARKit channels ───────────────────────
    //
    // Each emotion drives brow + eye + cheek + mouth channels
    // simultaneously. Weights ∈ [0,1].
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> EmotionTable
        = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal)
        {
            ["emo.joy"] = Frozen(
                ("mouthSmileLeft", 0.70), ("mouthSmileRight", 0.70),
                ("cheekSquintLeft", 0.40), ("cheekSquintRight", 0.40),
                ("eyeSquintLeft", 0.25), ("eyeSquintRight", 0.25)),

            ["emo.grief"] = Frozen(
                ("mouthFrownLeft", 0.65), ("mouthFrownRight", 0.65),
                ("browInnerUp", 0.55),
                ("browDownLeft", 0.30), ("browDownRight", 0.30),
                ("eyeSquintLeft", 0.30), ("eyeSquintRight", 0.30)),

            ["emo.awe"] = Frozen(
                ("eyeWideLeft", 0.70), ("eyeWideRight", 0.70),
                ("browOuterUpLeft", 0.55), ("browOuterUpRight", 0.55),
                ("browInnerUp", 0.40),
                ("jawOpen", 0.30)),

            ["emo.fear"] = Frozen(
                ("eyeWideLeft", 0.80), ("eyeWideRight", 0.80),
                ("browInnerUp", 0.65),
                ("browOuterUpLeft", 0.40), ("browOuterUpRight", 0.40),
                ("mouthStretchLeft", 0.35), ("mouthStretchRight", 0.35)),

            ["emo.anger"] = Frozen(
                ("browDownLeft", 0.75), ("browDownRight", 0.75),
                ("noseSneerLeft", 0.40), ("noseSneerRight", 0.40),
                ("mouthPressLeft", 0.45), ("mouthPressRight", 0.45),
                ("eyeSquintLeft", 0.35), ("eyeSquintRight", 0.35)),

            ["emo.serenity"] = Frozen(
                ("mouthSmileLeft", 0.20), ("mouthSmileRight", 0.20),
                ("eyeBlinkLeft", 0.10), ("eyeBlinkRight", 0.10)),

            ["emo.determination"] = Frozen(
                ("browDownLeft", 0.50), ("browDownRight", 0.50),
                ("mouthPressLeft", 0.55), ("mouthPressRight", 0.55),
                ("jawForward", 0.35)),

            ["emo.wonder"] = Frozen(
                ("browInnerUp", 0.50),
                ("browOuterUpLeft", 0.45), ("browOuterUpRight", 0.45),
                ("eyeWideLeft", 0.45), ("eyeWideRight", 0.45),
                ("mouthFunnel", 0.20)),
        };

    /// <summary>
    /// Look up the weighted ARKit channel dictionary for a viseme
    /// symbol (one of <see cref="HumanoidShapeKeyCatalog.Visemes"/>).
    /// Throws InvalidOperationException with namespaced reason on
    /// unknown symbols.
    /// </summary>
    public static IReadOnlyDictionary<string, double> MapViseme(string viseme)
    {
        if (viseme is null) throw new ArgumentNullException(nameof(viseme));
        if (!VisemeTable.TryGetValue(viseme, out var w))
            throw new InvalidOperationException(Ns + "|viseme-unknown|" + viseme);
        return w;
    }

    /// <summary>
    /// Look up the weighted ARKit channel dictionary for an emotion
    /// symbol (one of <see cref="HumanoidShapeKeyCatalog.Emotions"/>).
    /// Throws InvalidOperationException with namespaced reason on
    /// unknown symbols.
    /// </summary>
    public static IReadOnlyDictionary<string, double> MapEmotion(string emotion)
    {
        if (emotion is null) throw new ArgumentNullException(nameof(emotion));
        if (!EmotionTable.TryGetValue(emotion, out var w))
            throw new InvalidOperationException(Ns + "|emotion-unknown|" + emotion);
        return w;
    }

    /// <summary>All viseme symbols supported by this map.</summary>
    public static IReadOnlyCollection<string> SupportedVisemes => VisemeTable.Keys.ToArray();

    /// <summary>All emotion symbols supported by this map.</summary>
    public static IReadOnlyCollection<string> SupportedEmotions => EmotionTable.Keys.ToArray();

    /// <summary>
    /// Canonical JSON form of the entire (viseme + emotion) table.
    /// Keys ordinal-sorted at every level; weights formatted with
    /// invariant-culture "R" round-trip. Used to compute the
    /// pinned Blake2b hash.
    /// </summary>
    public static string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder(4096);
        sb.Append("{\"schema\":\"").Append(Schema).Append("\",");
        sb.Append("\"visemes\":");
        EmitTable(sb, VisemeTable, inv);
        sb.Append(",\"emotions\":");
        EmitTable(sb, EmotionTable, inv);
        sb.Append('}');
        return sb.ToString();
    }

    /// <summary>
    /// Blake2b-256 hex hash of <see cref="ToCanonicalJson"/>. This
    /// is the byte-identical determinism anchor pinned by the D2
    /// lock gate.
    /// </summary>
    public static string CanonicalHashBlake2b()
        => Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(ToCanonicalJson()), 32).Digest);

    // ─── helpers ─────────────────────────────────────────────────

    private static IReadOnlyDictionary<string, double> Frozen(params (string Channel, double Weight)[] pairs)
    {
        if (pairs.Length == 0)
            return new Dictionary<string, double>(StringComparer.Ordinal);
        var d = new Dictionary<string, double>(pairs.Length, StringComparer.Ordinal);
        foreach (var (c, w) in pairs)
        {
            // Refuse any channel not in the ARKit catalog; this is the
            // static guarantee that the map cannot drive fabricated
            // names.
            if (!ArkitBlendshapeCatalog.Contains(c))
                throw new InvalidOperationException(Ns + "|channel-not-in-arkit-catalog|" + c);
            if (w < 0.0 || w > 1.0)
                throw new InvalidOperationException(Ns + "|weight-out-of-range|" + c + "=" + w.ToString("R", CultureInfo.InvariantCulture));
            d[c] = w;
        }
        return d;
    }

    private static void EmitTable(
        StringBuilder sb,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> table,
        CultureInfo inv)
    {
        sb.Append('{');
        var symbols = table.Keys.OrderBy(s => s, StringComparer.Ordinal).ToArray();
        for (int i = 0; i < symbols.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('"').Append(symbols[i]).Append("\":{");
            var inner = table[symbols[i]];
            var channels = inner.Keys.OrderBy(s => s, StringComparer.Ordinal).ToArray();
            for (int j = 0; j < channels.Length; j++)
            {
                if (j > 0) sb.Append(',');
                sb.Append('"').Append(channels[j]).Append("\":")
                  .Append(inner[channels[j]].ToString("R", inv));
            }
            sb.Append('}');
        }
        sb.Append('}');
    }
}
