// Bharat Cinema OS · Tier 5.6 · BRF Phase 30 — Beauty Scalar &
// Rasa-Sangam Engine. The kernel that turns brother's "beauty and
// attraction" north star into a measured, signed, gateable metric.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Brf.V1;

public static class BeautyKernel
{
    public const string Ns = "cinema.world.brf.beauty";

    /// <summary>Compute Beauty as the 4th-root geometric mean.</summary>
    public static double ComputeBeauty(BeautyHarmonics h)
    {
        if (h is null) throw new InvalidOperationException(Reason("harmonics-null"));
        ValidateHarmonic(h.HVisual,   nameof(h.HVisual));
        ValidateHarmonic(h.HAcoustic, nameof(h.HAcoustic));
        ValidateHarmonic(h.HTemporal, nameof(h.HTemporal));
        ValidateHarmonic(h.HField,    nameof(h.HField));
        var product = h.HVisual * h.HAcoustic * h.HTemporal * h.HField;
        if (product <= 0.0) return 0.0;                  // any zero kills beauty
        return Math.Pow(product, 0.25);
    }

    private static void ValidateHarmonic(double v, string n)
    {
        if (double.IsNaN(v) || double.IsInfinity(v))
            throw new InvalidOperationException(Reason($"{n}-not-finite"));
        if (v < BeautyHarmonics.HMin || v > BeautyHarmonics.HMax)
            throw new InvalidOperationException(Reason($"{n}-oor|{v}"));
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class BeautyFrameSigner
{
    public const string Ns = "cinema.world.brf.beauty.frame";

    public static BeautyFrame Mint(
        string frameId,
        LokaAnchorId anchorRef,
        GenreId genre,
        BeautyHarmonics harmonics,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(frameId)) throw new InvalidOperationException(Reason("frame-id-blank"));
        if (!Enum.IsDefined(typeof(LokaAnchorId), anchorRef)) throw new InvalidOperationException(Reason($"anchor-undef|{anchorRef}"));
        if (!Enum.IsDefined(typeof(GenreId), genre))           throw new InvalidOperationException(Reason($"genre-undef|{genre}"));
        var beauty = BeautyKernel.ComputeBeauty(harmonics);
        if (beauty < BeautyFrame.BeautyMin || beauty > BeautyFrame.BeautyMax)
            throw new InvalidOperationException(Reason($"beauty-oor|{beauty}"));

        var reasons = new List<string>
        {
            $"{Ns}/H_v={harmonics.HVisual:F4}",
            $"{Ns}/H_a={harmonics.HAcoustic:F4}",
            $"{Ns}/H_t={harmonics.HTemporal:F4}",
            $"{Ns}/H_f={harmonics.HField:F4}",
            $"{Ns}/beauty={beauty:F4}",
        };
        // If any harmonic equals 0, append an explicit "killed-by" reason.
        if (harmonics.HVisual   == 0.0) reasons.Add($"{Ns}/killed-by=H_v");
        if (harmonics.HAcoustic == 0.0) reasons.Add($"{Ns}/killed-by=H_a");
        if (harmonics.HTemporal == 0.0) reasons.Add($"{Ns}/killed-by=H_t");
        if (harmonics.HField    == 0.0) reasons.Add($"{Ns}/killed-by=H_f");

        var draft = new BeautyFrame(
            Schema:              BeautyFrame.SchemaTag,
            FrameId:             frameId,
            AnchorRef:           anchorRef,
            Genre:               genre,
            GenreOrdinal:        (int)genre,
            Harmonics:           harmonics,
            BeautyFrameScore:    beauty,
            ReasonTrace:         reasons,
            FrameHashBlake2bHex: "",
            SignatureHex:        "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            FrameHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BeautyFrame f, BigInteger eExp, BigInteger n)
    {
        if (f is null) return false;
        if (f.Schema != BeautyFrame.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(f.FrameId)) return false;
        if (!Enum.IsDefined(typeof(LokaAnchorId), f.AnchorRef)) return false;
        if (!Enum.IsDefined(typeof(GenreId), f.Genre)) return false;
        if (f.GenreOrdinal != (int)f.Genre) return false;
        if (f.Harmonics is null) return false;
        if (f.ReasonTrace is null || f.ReasonTrace.Count < BeautyFrame.MinReasonTraceCount) return false;
        // Stored BeautyFrameScore must match recomputation from harmonics.
        double expected;
        try { expected = BeautyKernel.ComputeBeauty(f.Harmonics); } catch { return false; }
        if (Math.Abs(expected - f.BeautyFrameScore) > 1e-9) return false;

        var draft = f with { FrameHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), f.FrameHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(f.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] CanonicalJson(BeautyFrame f)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", f.Schema);
            w.WriteString("frame",  f.FrameId);
            w.WriteNumber("anchor", (int)f.AnchorRef);
            w.WriteNumber("genre",  (int)f.Genre);
            w.WriteStartArray("H");
            w.WriteNumberValue(f.Harmonics.HVisual);
            w.WriteNumberValue(f.Harmonics.HAcoustic);
            w.WriteNumberValue(f.Harmonics.HTemporal);
            w.WriteNumberValue(f.Harmonics.HField);
            w.WriteEndArray();
            w.WriteNumber("beauty", f.BeautyFrameScore);
            w.WriteStartArray("reasons");
            foreach (var r in f.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";

    /// <summary>
    /// Aggregate the average Beauty score across a sequence of frames.
    /// Phase 32 will use this to enforce "Beauty average \u2265 0.65 across Film#1".
    /// </summary>
    public static double AverageBeauty(IReadOnlyList<BeautyFrame> frames)
    {
        if (frames is null || frames.Count == 0) return 0.0;
        double sum = 0.0;
        foreach (var f in frames) sum += f.BeautyFrameScore;
        return sum / frames.Count;
    }
}
