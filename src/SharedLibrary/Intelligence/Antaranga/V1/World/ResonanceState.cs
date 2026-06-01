// Bharat Cinema OS · N10 sub-step N10.3 · ResonanceState + signer.
//
// Character's signed emotional history. AntarangaGenerator derives
// scene geometry from this. v0 surrogate for PCDU CharacterSoulManifest.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public sealed record ResonanceState(
    string Schema,
    string SoulId,
    string RasaHistoryCsv,
    string UnresolvedVerbsCsv,
    string RelationshipsCsv,
    string StateHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.antaranga.resonance.v1";
}

public static class ResonanceStateSigner
{
    public const string Ns = "cinema.antaranga.resonance";

    public static ResonanceState Assemble(
        string soulId,
        string rasaHistoryCsv,
        string unresolvedVerbsCsv,
        string relationshipsCsv)
    {
        if (string.IsNullOrWhiteSpace(soulId))
            throw new InvalidOperationException(Reason("soul-id-empty"));
        if (string.IsNullOrWhiteSpace(rasaHistoryCsv))
            throw new InvalidOperationException(Reason("rasa-history-empty"));

        // Light shape validation: each rasa-history row "rasa:weightBp".
        foreach (var row in rasaHistoryCsv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = row.Split(':');
            if (parts.Length != 2 || string.IsNullOrEmpty(parts[0]))
                throw new InvalidOperationException(Reason("rasa-history-malformed"));
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bp)
                || bp < 0 || bp > 10000)
                throw new InvalidOperationException(Reason("rasa-history-malformed"));
        }
        // Relationships: "soulId:depthBp".
        if (!string.IsNullOrEmpty(relationshipsCsv))
        {
            foreach (var row in relationshipsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = row.Split(':');
                if (parts.Length != 2 || string.IsNullOrEmpty(parts[0]))
                    throw new InvalidOperationException(Reason("relationships-malformed"));
                if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bp)
                    || bp < 0 || bp > 10000)
                    throw new InvalidOperationException(Reason("relationships-malformed"));
            }
        }
        // Unresolved verbs: comma-separated verb ids.
        if (!string.IsNullOrEmpty(unresolvedVerbsCsv))
        {
            foreach (var v in unresolvedVerbsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries))
                if (string.IsNullOrWhiteSpace(v))
                    throw new InvalidOperationException(Reason("unresolved-verbs-malformed"));
        }

        return new ResonanceState(
            Schema:             ResonanceState.SchemaTag,
            SoulId:             soulId,
            RasaHistoryCsv:     rasaHistoryCsv,
            UnresolvedVerbsCsv: unresolvedVerbsCsv ?? "",
            RelationshipsCsv:   relationshipsCsv   ?? "",
            StateHashBlake2b:   "",
            SignatureHex:       "");
    }

    private static byte[] CanonicalJson(ResonanceState r)
    {
        var stripped = r with { StateHashBlake2b = "", SignatureHex = "" };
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

    public static ResonanceState Sign(ResonanceState r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            StateHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ResonanceState r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.StateHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))     return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.StateHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static int RelationshipCount(string relationshipsCsv)
    {
        if (string.IsNullOrEmpty(relationshipsCsv)) return 0;
        return relationshipsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
