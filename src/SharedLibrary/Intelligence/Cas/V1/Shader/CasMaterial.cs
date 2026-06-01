// Bharat Cinema OS · N13 sub-step N13.3 · CasMaterial + signer.
//
// Wraps a base PBR material id + a list of per-nativity
// CulturalAnisotropyTerm rows. Empty term list is allowed
// (safe-default fallback to base PBR).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cas.V1.Shader;

public readonly record struct CasTermRow(
    string Lane,
    int    AlphaBp,
    int    BetaBp,
    int    RotMilli);

public sealed record CasMaterial(
    string Schema,
    string BaseMaterialId,
    string AnisotropyTermsCsv,
    int    TermCount,
    string MaterialHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cas.material.v1";
}

public static class CasMaterialSigner
{
    public const string Ns = "cinema.cas.material";

    public static CasMaterial Assemble(
        string                     baseMaterialId,
        IReadOnlyList<CasTermRow>  terms)
    {
        if (string.IsNullOrWhiteSpace(baseMaterialId))
            throw new InvalidOperationException(Reason("base-material-id-empty"));
        ArgumentNullException.ThrowIfNull(terms);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in terms)
        {
            if (!CasNativityLanes.IsLane(row.Lane))
                throw new InvalidOperationException(Reason("term-lane-not-in-catalogue"));
            if (row.AlphaBp  < 0 || row.AlphaBp  > 10000) throw new InvalidOperationException(Reason("term-malformed"));
            if (row.BetaBp   < 0 || row.BetaBp   > 10000) throw new InvalidOperationException(Reason("term-malformed"));
            if (row.RotMilli < -360000 || row.RotMilli > 360000) throw new InvalidOperationException(Reason("term-malformed"));
            if (!seen.Add(row.Lane))
                throw new InvalidOperationException(Reason("term-lane-duplicate"));
        }

        var ordered = terms
            .OrderBy(r => r.Lane, StringComparer.Ordinal)
            .Select(r => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}:{3}",
                r.Lane, r.AlphaBp, r.BetaBp, r.RotMilli));
        var csv = string.Join(";", ordered);

        return new CasMaterial(
            Schema:              CasMaterial.SchemaTag,
            BaseMaterialId:      baseMaterialId,
            AnisotropyTermsCsv:  csv,
            TermCount:           terms.Count,
            MaterialHashBlake2b: "",
            SignatureHex:        "");
    }

    private static byte[] CanonicalJson(CasMaterial m)
    {
        var stripped = m with { MaterialHashBlake2b = "", SignatureHex = "" };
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

    public static CasMaterial Sign(CasMaterial m, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return m with
        {
            MaterialHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CasMaterial m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (string.IsNullOrEmpty(m.MaterialHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex))        return false;
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.MaterialHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    /// <summary>Returns true if a term for the given lane is present.</summary>
    public static bool TryLookupTerm(
        string csv,
        string lane,
        out int alphaBp,
        out int betaBp,
        out int rotMilli)
    {
        alphaBp = betaBp = rotMilli = 0;
        if (string.IsNullOrEmpty(csv) || string.IsNullOrEmpty(lane)) return false;

        foreach (var row in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = row.Split(':');
            if (parts.Length != 4) continue;
            if (!string.Equals(parts[0], lane, StringComparison.Ordinal)) continue;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out alphaBp))  return false;
            if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out betaBp))   return false;
            if (!int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out rotMilli)) return false;
            return true;
        }
        return false;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
