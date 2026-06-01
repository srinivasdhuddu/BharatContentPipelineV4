// Bharat Cinema OS · N5 sub-step N5.4 · AadTasteVectorSigner.
//
// NES pattern. Ns "cinema.aad.taste". Charter triple. Field-invariant
// validation:
//   - RasaWeightsCsv parses to exactly RasaAxes (8 entries),
//     sorted ordinal by axis name, basis-points summing to 10000.
//   - FrameRhythmBiasMilli ∈ [-1000..1000].
//   - LightingMotifTag ∈ AadTasteVector.LightingMotifs.
//   - PaletteSkewLabMilli is "L:i,a:i,b:i" with each int in [-1000..1000].
//   - VisemeRestraintBp ∈ [0..10000].
//   - OperatorOverrideTag empty (§14 "no operator in the loop").

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public static class AadTasteVectorSigner
{
    public const string Ns = "cinema.aad.taste";

    public const int RasaSumBp     = 10000;
    public const int MinRhythmMil  = -1000;
    public const int MaxRhythmMil  =  1000;
    public const int MinPaletteMil = -1000;
    public const int MaxPaletteMil =  1000;
    public const int MinVisemeBp   = 0;
    public const int MaxVisemeBp   = 10000;

    public static AadTasteVector Assemble(
        string anchorHashBlake2b,
        string priorFeatureHashBlake2b,
        string beatHashBlake2b,
        long   seed,
        string rasaWeightsCsv,
        int    rhythmBiasMilli,
        string lightingMotifTag,
        string paletteSkewLabMilli,
        int    visemeRestraintBp,
        string operatorOverrideTag)
    {
        if (string.IsNullOrEmpty(anchorHashBlake2b))       throw new InvalidOperationException(Reason("anchor-hash-empty"));
        if (string.IsNullOrEmpty(priorFeatureHashBlake2b)) throw new InvalidOperationException(Reason("prior-feature-hash-empty"));
        if (string.IsNullOrEmpty(beatHashBlake2b))         throw new InvalidOperationException(Reason("beat-hash-empty"));

        // Rasa CSV invariant.
        if (!TryParseRasaCsv(rasaWeightsCsv, out var weights, out var sum) ||
            sum != RasaSumBp ||
            !RasaKeysCanonical(weights))
            throw new InvalidOperationException(Reason("rasa-weights-csv-malformed-or-not-summing-10000"));

        if (rhythmBiasMilli < MinRhythmMil || rhythmBiasMilli > MaxRhythmMil)
            throw new InvalidOperationException(Reason("rhythm-bias-out-of-range"));

        if (!AadTasteVector.LightingMotifs.Any(t => string.Equals(t, lightingMotifTag, StringComparison.Ordinal)))
            throw new InvalidOperationException(Reason("lighting-motif-unknown:" + (lightingMotifTag ?? string.Empty)));

        if (!TryParsePaletteSkew(paletteSkewLabMilli))
            throw new InvalidOperationException(Reason("palette-skew-lab-milli-malformed"));

        if (visemeRestraintBp < MinVisemeBp || visemeRestraintBp > MaxVisemeBp)
            throw new InvalidOperationException(Reason("viseme-restraint-bp-out-of-range"));

        if (!string.IsNullOrEmpty(operatorOverrideTag))
            throw new InvalidOperationException(Reason("operator-override-refused"));

        return new AadTasteVector(
            Schema:                  AadTasteVector.SchemaTag,
            AnchorHashBlake2b:       anchorHashBlake2b,
            PriorFeatureHashBlake2b: priorFeatureHashBlake2b,
            BeatHashBlake2b:         beatHashBlake2b,
            Seed:                    seed,
            RasaWeightsCsv:          rasaWeightsCsv,
            RhythmBiasMilli:         rhythmBiasMilli,
            LightingMotifTag:        lightingMotifTag,
            PaletteSkewLabMilli:     paletteSkewLabMilli,
            VisemeRestraintBp:       visemeRestraintBp,
            OperatorOverrideTag:     "",
            TasteHashBlake2b:        "",
            SignatureHex:            "");
    }

    internal static bool TryParseRasaCsv(string? csv, out IReadOnlyList<KeyValuePair<string,int>> kv, out long sum)
    {
        kv  = Array.Empty<KeyValuePair<string,int>>();
        sum = 0;
        if (string.IsNullOrEmpty(csv)) return false;
        var parts = csv.Split(',');
        if (parts.Length != AadTasteVector.RasaAxes.Count) return false;
        var list = new List<KeyValuePair<string,int>>(parts.Length);
        foreach (var p in parts)
        {
            var seg = p.Split(':');
            if (seg.Length != 2) return false;
            if (!int.TryParse(seg[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bp)) return false;
            if (bp < 0 || bp > RasaSumBp) return false;
            list.Add(new KeyValuePair<string,int>(seg[0], bp));
            sum += bp;
        }
        kv = list;
        return true;
    }

    internal static bool RasaKeysCanonical(IReadOnlyList<KeyValuePair<string,int>> kv)
    {
        for (var i = 0; i < AadTasteVector.RasaAxes.Count; i++)
            if (!string.Equals(kv[i].Key, AadTasteVector.RasaAxes[i], StringComparison.Ordinal)) return false;
        return true;
    }

    internal static bool TryParsePaletteSkew(string? s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        var parts = s.Split(',');
        if (parts.Length != 3) return false;
        string[] labels = { "L:", "a:", "b:" };
        for (var i = 0; i < 3; i++)
        {
            if (!parts[i].StartsWith(labels[i], StringComparison.Ordinal)) return false;
            if (!int.TryParse(parts[i][labels[i].Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) return false;
            if (v < MinPaletteMil || v > MaxPaletteMil) return false;
        }
        return true;
    }

    private static byte[] CanonicalJson(AadTasteVector r)
    {
        var stripped = r with { TasteHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static AadTasteVector Sign(AadTasteVector r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            TasteHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AadTasteVector r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.TasteHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))     return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.TasteHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
