// Bharat Cinema OS - Epic CTVE-3 - LipsyncTruthGuard.
// Cinematic Truth Verification Engine, axis #3: "do the
// phonemes line up with the mouth?". Deterministic; no ML.
//
// Inputs:
//   phonemes      : ordered list of (timeMs, label). Each entry
//                   is the onset time of a phoneme on the audio
//                   track. Times must be non-negative and
//                   strictly non-decreasing.
//   mouthShapes   : ordered list of (timeMs, shape). Each entry
//                   is a sampled mouth-shape on the render track.
//                   A "transition" is a consecutive pair where
//                   the shape label changes; the transition time
//                   is the second entry's time.
//
// Algorithm:
//   - require >= 1 phoneme, >= 2 mouth-shape samples, >= 1
//     transition
//   - for each phoneme p_i, desync_i = min over all transitions
//     t_k of |p_i.timeMs - t_k.timeMs|
//   - max_desync = max(desync_i). mean_desync = avg(desync_i).
//   - REJECT if max_desync >= toleranceMs  (CTVE DoD #6: a
//     phoneme desynced by 200 ms MUST trip LipsyncTruth at
//     default tolerance 120)
//   - otherwise PASS
//
// Ns cinema.ctve.lipsync.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ctve.V1;

public readonly record struct PhonemeOnset(double TimeMs, string Label);
public readonly record struct MouthShapeSample(double TimeMs, string Shape);

public static class LipsyncTruthGuard
{
    public const string Ns = "cinema.ctve.lipsync";

    public static LipsyncTruthReceipt Inspect(
        string beatId,
        IReadOnlyList<PhonemeOnset> phonemes,
        IReadOnlyList<MouthShapeSample> mouthShapes,
        double toleranceMs = LipsyncTruthReceipt.DefaultToleranceMs)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        ArgumentNullException.ThrowIfNull(phonemes);
        ArgumentNullException.ThrowIfNull(mouthShapes);
        if (phonemes.Count == 0) throw new InvalidOperationException(Reason("phonemes-empty"));
        if (mouthShapes.Count < 2)
            throw new InvalidOperationException(Reason("mouth-shapes-insufficient|need>=2|got=" + mouthShapes.Count.ToString(CultureInfo.InvariantCulture)));
        if (toleranceMs <= 0.0 || toleranceMs > 10_000.0)
            throw new InvalidOperationException(Reason("tolerance-out-of-range|tolerance=" + toleranceMs.ToString("F3", CultureInfo.InvariantCulture)));

        // Validate phonemes.
        double lastT = -1.0;
        for (int i = 0; i < phonemes.Count; i++)
        {
            var p = phonemes[i];
            if (string.IsNullOrWhiteSpace(p.Label))
                throw new InvalidOperationException(Reason("phoneme-label-empty|index=" + i.ToString(CultureInfo.InvariantCulture)));
            if (p.TimeMs < 0.0)
                throw new InvalidOperationException(Reason($"phoneme-time-negative|index={i}|time={p.TimeMs.ToString("F3", CultureInfo.InvariantCulture)}"));
            if (p.TimeMs < lastT)
                throw new InvalidOperationException(Reason($"phoneme-time-not-monotonic|index={i}|time={p.TimeMs.ToString("F3", CultureInfo.InvariantCulture)}|prev={lastT.ToString("F3", CultureInfo.InvariantCulture)}"));
            lastT = p.TimeMs;
        }

        // Validate mouth shapes.
        lastT = -1.0;
        for (int i = 0; i < mouthShapes.Count; i++)
        {
            var m = mouthShapes[i];
            if (string.IsNullOrWhiteSpace(m.Shape))
                throw new InvalidOperationException(Reason("mouth-shape-label-empty|index=" + i.ToString(CultureInfo.InvariantCulture)));
            if (m.TimeMs < 0.0)
                throw new InvalidOperationException(Reason($"mouth-shape-time-negative|index={i}|time={m.TimeMs.ToString("F3", CultureInfo.InvariantCulture)}"));
            if (m.TimeMs < lastT)
                throw new InvalidOperationException(Reason($"mouth-shape-time-not-monotonic|index={i}|time={m.TimeMs.ToString("F3", CultureInfo.InvariantCulture)}|prev={lastT.ToString("F3", CultureInfo.InvariantCulture)}"));
            lastT = m.TimeMs;
        }

        // Transitions.
        var transitions = new List<double>();
        for (int i = 1; i < mouthShapes.Count; i++)
        {
            if (!string.Equals(mouthShapes[i].Shape, mouthShapes[i - 1].Shape, StringComparison.Ordinal))
                transitions.Add(mouthShapes[i].TimeMs);
        }
        if (transitions.Count == 0)
            throw new InvalidOperationException(Reason("mouth-shapes-no-transitions|count=" + mouthShapes.Count.ToString(CultureInfo.InvariantCulture)));

        // Desync per phoneme = min |p.t - transition.t|.
        double maxDesync = 0.0;
        int maxIdx = 0;
        double sumDesync = 0.0;
        for (int i = 0; i < phonemes.Count; i++)
        {
            double pT = phonemes[i].TimeMs;
            double best = double.PositiveInfinity;
            for (int k = 0; k < transitions.Count; k++)
            {
                double d = Math.Abs(pT - transitions[k]);
                if (d < best) best = d;
            }
            sumDesync += best;
            if (best > maxDesync) { maxDesync = best; maxIdx = i; }
        }
        double meanDesync = sumDesync / phonemes.Count;

        // Track hash (deterministic canonicalisation of both tracks).
        var sbMer = new StringBuilder();
        sbMer.Append("phonemes:");
        for (int i = 0; i < phonemes.Count; i++)
        {
            if (i > 0) sbMer.Append('|');
            sbMer.Append(phonemes[i].Label).Append('@').Append(phonemes[i].TimeMs.ToString("F3", CultureInfo.InvariantCulture));
        }
        sbMer.Append("||mouths:");
        for (int i = 0; i < mouthShapes.Count; i++)
        {
            if (i > 0) sbMer.Append('|');
            sbMer.Append(mouthShapes[i].Shape).Append('@').Append(mouthShapes[i].TimeMs.ToString("F3", CultureInfo.InvariantCulture));
        }
        string trackHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(sbMer.ToString()), 32).Digest);

        bool pass;
        string reason;
        if (maxDesync >= toleranceMs)
        {
            pass = false;
            reason = Reason($"reject|phoneme-index={maxIdx}|desync={maxDesync.ToString("F3", CultureInfo.InvariantCulture)}|tolerance={toleranceMs.ToString("F3", CultureInfo.InvariantCulture)}");
        }
        else
        {
            pass = true;
            reason = Reason($"pass|max-desync={maxDesync.ToString("F3", CultureInfo.InvariantCulture)}|mean={meanDesync.ToString("F3", CultureInfo.InvariantCulture)}|tolerance={toleranceMs.ToString("F3", CultureInfo.InvariantCulture)}");
        }

        return new LipsyncTruthReceipt(
            Schema: LipsyncTruthReceipt.SchemaTag,
            BeatId: beatId,
            PhonemeCount: phonemes.Count,
            MouthShapeCount: mouthShapes.Count,
            TransitionCount: transitions.Count,
            ToleranceMs: toleranceMs,
            MaxDesyncMs: maxDesync,
            MaxDesyncPhonemeIndex: maxIdx,
            MeanDesyncMs: meanDesync,
            Pass: pass,
            Reason: reason,
            TrackHashBlake2b: trackHex,
            GuardHashBlake2b: "",
            SignatureHex: "");
    }

    public static LipsyncTruthReceipt Sign(LipsyncTruthReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            GuardHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LipsyncTruthReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.GuardHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.GuardHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalJson(LipsyncTruthReceipt r)
    {
        var stripped = r with { GuardHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
