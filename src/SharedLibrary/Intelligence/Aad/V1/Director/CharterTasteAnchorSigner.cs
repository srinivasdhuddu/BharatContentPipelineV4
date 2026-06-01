// Bharat Cinema OS · N5 sub-step N5.1 · CharterTasteAnchorSigner.
//
// NES pattern. Ns "cinema.aad.anchor". Charter triple D=2753, E=17,
// N=3233 for fixtures.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public static class CharterTasteAnchorSigner
{
    public const string Ns = "cinema.aad.anchor";

    public static CharterTasteAnchor Assemble(string anchorBodyJson)
    {
        if (string.IsNullOrWhiteSpace(anchorBodyJson))
            throw new InvalidOperationException(Reason("anchor-body-empty"));
        return new CharterTasteAnchor(
            Schema:            CharterTasteAnchor.SchemaTag,
            AnchorBodyJson:    anchorBodyJson,
            AnchorHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(CharterTasteAnchor r)
    {
        var stripped = r with { AnchorHashBlake2b = "", SignatureHex = "" };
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

    public static CharterTasteAnchor Sign(CharterTasteAnchor r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AnchorHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CharterTasteAnchor r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.AnchorHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AnchorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
