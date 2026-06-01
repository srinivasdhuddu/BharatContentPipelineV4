// Bharat Cinema OS - Phase D3 - ArkitBlendshapeKeyframeEmitter.
//
// Pure-static signer producing a deterministic
// ArkitBlendshapeKeyframeBundle from:
//   - an aligned phoneme onset stream (e.g. PhonemeAligner output)
//     whose Label is one of HumanoidShapeKeyCatalog.Visemes,
//   - optionally an emotion onset stream whose Label is one of
//     HumanoidShapeKeyCatalog.Emotions.
//
// For each phoneme onset, MapViseme(label) produces the weighted
// ARKit channel set; one keyframe (TimeMs, Channel, Weight) is
// emitted per non-zero (channel, weight) pair. Same for emotions.
// Final keyframe order is canonical: sorted by (TimeMs ASC,
// Channel ordinal ASC, Weight ASC) so byte-identical replay is
// guaranteed across machines.
//
// Reason-trace Ns = "rcos.pae.keyframes".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1;

public static class ArkitBlendshapeKeyframeEmitter
{
    public const string Ns = "rcos.pae.keyframes";

    public static ArkitBlendshapeKeyframeBundle Assemble(
        string beatId,
        string nativityAxisTag,
        IReadOnlyList<PhonemeOnset> phonemes,
        IReadOnlyList<EmotionOnset>? emotions = null)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        ArgumentNullException.ThrowIfNull(phonemes);
        emotions ??= Array.Empty<EmotionOnset>();

        var inv = CultureInfo.InvariantCulture;
        var raw = new List<ArkitBlendshapeKeyframe>(capacity: phonemes.Count * 4 + emotions.Count * 6);

        // --- Phonemes -> viseme channel keyframes ---
        for (int i = 0; i < phonemes.Count; i++)
        {
            var p = phonemes[i];
            if (!double.IsFinite(p.TimeMs) || p.TimeMs < 0.0)
                throw new InvalidOperationException(Reason($"phoneme-time-non-finite-or-negative|i={i}|t={p.TimeMs.ToString("R", inv)}"));
            if (string.IsNullOrWhiteSpace(p.Label))
                throw new InvalidOperationException(Reason($"phoneme-label-empty|i={i}"));
            // MapViseme throws "viseme-unknown" if not in catalog -
            // propagates as namespaced reason from PhonemeArkitMap.
            var dict = PhonemeArkitMap.MapViseme(p.Label);
            foreach (var kv in dict)
                raw.Add(new ArkitBlendshapeKeyframe(p.TimeMs, kv.Key, kv.Value));
        }

        // --- Emotions -> emotion channel keyframes ---
        for (int i = 0; i < emotions.Count; i++)
        {
            var e = emotions[i];
            if (!double.IsFinite(e.TimeMs) || e.TimeMs < 0.0)
                throw new InvalidOperationException(Reason($"emotion-time-non-finite-or-negative|i={i}|t={e.TimeMs.ToString("R", inv)}"));
            if (string.IsNullOrWhiteSpace(e.Label))
                throw new InvalidOperationException(Reason($"emotion-label-empty|i={i}"));
            var dict = PhonemeArkitMap.MapEmotion(e.Label);
            foreach (var kv in dict)
                raw.Add(new ArkitBlendshapeKeyframe(e.TimeMs, kv.Key, kv.Value));
        }

        // --- Canonical sort (TimeMs ASC, Channel ord ASC, Weight ASC) ---
        var canonical = raw
            .OrderBy(k => k.TimeMs)
            .ThenBy(k => k.Channel, StringComparer.Ordinal)
            .ThenBy(k => k.Weight)
            .ToArray();

        var sourcePhonemeHash = HashOnsets(phonemes.Select(p => (p.TimeMs, p.Label)));
        var sourceEmotionHash = HashOnsets(emotions.Select(e => (e.TimeMs, e.Label)));

        return new ArkitBlendshapeKeyframeBundle(
            Schema:                        ArkitBlendshapeKeyframeBundle.SchemaTag,
            BeatId:                        beatId,
            NativityAxisTag:               nativityAxisTag,
            PhonemeCount:                  phonemes.Count,
            EmotionCount:                  emotions.Count,
            KeyframeCount:                 canonical.Length,
            Keyframes:                     canonical,
            SourcePhonemeTrackHashBlake2b: sourcePhonemeHash,
            SourceEmotionTrackHashBlake2b: sourceEmotionHash,
            KeyframeHashBlake2b:           "",
            SignatureHex:                  "");
    }

    public static ArkitBlendshapeKeyframeBundle Sign(
        ArkitBlendshapeKeyframeBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            KeyframeHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ArkitBlendshapeKeyframeBundle r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.KeyframeHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))        return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.KeyframeHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    // ─── helpers ─────────────────────────────────────────────────

    private static byte[] CanonicalJson(ArkitBlendshapeKeyframeBundle r)
    {
        var stripped = r with { KeyframeHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    private static string HashOnsets(IEnumerable<(double TimeMs, string Label)> onsets)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder(256);
        sb.Append('[');
        bool first = true;
        foreach (var o in onsets)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append('{').Append("\"t\":").Append(o.TimeMs.ToString("R", inv))
              .Append(",\"l\":\"").Append(o.Label).Append("\"}");
        }
        sb.Append(']');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
