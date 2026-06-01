// Bharat Cinema OS · N12 sub-step N12.1 · AttentionImportanceMap + signer.
//
// Signed 2-D attention-weight grid. v0 surrogate for E37 DCA
// AttentionVector. Weights are integer basis-points 0..65535.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ras.V1.Sampler;

public sealed record AttentionImportanceMap(
    string Schema,
    int    Width,
    int    Height,
    string WeightsBp16Csv,
    string MapHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ras.attention.v1";
}

public static class AttentionImportanceMapSigner
{
    public const string Ns = "cinema.ras.attention";

    public static AttentionImportanceMap Assemble(
        int    width,
        int    height,
        string weightsBp16Csv)
    {
        if (width  <= 0) throw new InvalidOperationException(Reason("width-non-positive"));
        if (height <= 0) throw new InvalidOperationException(Reason("height-non-positive"));
        if (string.IsNullOrWhiteSpace(weightsBp16Csv))
            throw new InvalidOperationException(Reason("weights-csv-empty"));

        var parts = weightsBp16Csv.Split(',', StringSplitOptions.None);
        var expected = (long)width * height;
        if (parts.Length != expected)
            throw new InvalidOperationException(Reason("weights-count-mismatch"));

        long total = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bp))
                throw new InvalidOperationException(Reason("weights-malformed"));
            if (bp < 0 || bp > 65535)
                throw new InvalidOperationException(Reason("weights-out-of-range"));
            total += bp;
        }
        if (total == 0)
            throw new InvalidOperationException(Reason("weights-all-zero"));

        return new AttentionImportanceMap(
            Schema:         AttentionImportanceMap.SchemaTag,
            Width:          width,
            Height:         height,
            WeightsBp16Csv: weightsBp16Csv,
            MapHashBlake2b: "",
            SignatureHex:   "");
    }

    private static byte[] CanonicalJson(AttentionImportanceMap m)
    {
        var stripped = m with { MapHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static AttentionImportanceMap Sign(AttentionImportanceMap m, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return m with
        {
            MapHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex   = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AttentionImportanceMap m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (string.IsNullOrEmpty(m.MapHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex))   return false;
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.MapHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    /// <summary>Returns the argmax cell (x, y) and its weight in basis points.</summary>
    public static (int X, int Y, int Bp) ArgmaxCell(AttentionImportanceMap m)
    {
        ArgumentNullException.ThrowIfNull(m);
        var parts = m.WeightsBp16Csv.Split(',');
        var peakIdx = 0; var peakBp = -1;
        for (var i = 0; i < parts.Length; i++)
        {
            var bp = int.Parse(parts[i], CultureInfo.InvariantCulture);
            if (bp > peakBp) { peakBp = bp; peakIdx = i; }
        }
        return (peakIdx % m.Width, peakIdx / m.Width, peakBp);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
