// Bharat Cinema OS · N9 sub-step N9.4 · CharacterProportions + signer.
//
// Shim record carrying the body-proportions opaque JSON AND the
// per-character permitted-verbs subset. Once PCDU CharacterKit
// wiring lands, this becomes a thin adaptor over CharacterKit;
// for v0 it stands alone.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Kvl.V1.Library;

public sealed record CharacterProportions(
    string Schema,
    string ProportionsBodyJson,
    string PermittedVerbsCsv,
    string ProportionsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.kvl.proportions.v1";
}

public static class CharacterProportionsSigner
{
    public const string Ns = "cinema.kvl.proportions";

    public static CharacterProportions Assemble(string proportionsBodyJson, IReadOnlyList<string> permittedVerbs)
    {
        if (string.IsNullOrWhiteSpace(proportionsBodyJson))
            throw new InvalidOperationException(Reason("proportions-body-empty"));
        ArgumentNullException.ThrowIfNull(permittedVerbs);
        if (permittedVerbs.Count == 0)
            throw new InvalidOperationException(Reason("permitted-empty"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var v in permittedVerbs)
        {
            if (string.IsNullOrEmpty(v) || !KaranaVerbCatalogue.IsInCatalogue(v))
                throw new InvalidOperationException(Reason("permitted-verb-not-in-catalogue"));
            if (!seen.Add(v))
                throw new InvalidOperationException(Reason("permitted-duplicate"));
        }
        var canonical = string.Join(",", permittedVerbs.OrderBy(v => v, StringComparer.Ordinal));

        return new CharacterProportions(
            Schema:                 CharacterProportions.SchemaTag,
            ProportionsBodyJson:    proportionsBodyJson,
            PermittedVerbsCsv:      canonical,
            ProportionsHashBlake2b: "",
            SignatureHex:           "");
    }

    public static bool IsPermitted(CharacterProportions r, string verbId)
    {
        if (r is null || string.IsNullOrEmpty(r.PermittedVerbsCsv) || string.IsNullOrEmpty(verbId)) return false;
        foreach (var v in r.PermittedVerbsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (string.Equals(v, verbId, StringComparison.Ordinal)) return true;
        return false;
    }

    private static byte[] CanonicalJson(CharacterProportions r)
    {
        var stripped = r with { ProportionsHashBlake2b = "", SignatureHex = "" };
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

    public static CharacterProportions Sign(CharacterProportions r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ProportionsHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CharacterProportions r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ProportionsHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))           return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ProportionsHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
