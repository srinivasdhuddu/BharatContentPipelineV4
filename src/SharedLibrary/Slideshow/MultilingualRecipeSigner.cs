using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 2.1 — bundle-level signer.
/// Mirrors RecipeSigner: canonical JSON (with hash+signature stripped) ->
/// Blake2b-256 -> textbook RSA signature with the same key trio. Verify
/// re-hashes and uses BigInteger.ModPow(signature, e, n) == digest.
/// </summary>
public static class MultilingualRecipeSigner
{
    private const string Ns = "VL.cog.multilingual.signer";

    public static MultilingualRecipe Sign(MultilingualRecipe r, BigInteger d, BigInteger e, BigInteger n)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        var bytes = CanonicalJson(r);
        var digest = Blake2bHash.Hash(bytes, 32).Digest;
        var msg = new BigInteger(digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(digest),
            BundleSignatureHex = sig.ToString("X")
        };
    }

    public static bool Verify(MultilingualRecipe r, BigInteger e, BigInteger n)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        if (string.IsNullOrEmpty(r.BundleSignatureHex) || string.IsNullOrEmpty(r.BundleHashBlake2b))
            return false;
        var bytes = CanonicalJson(r);
        var digest = Blake2bHash.Hash(bytes, 32).Digest;
        var msg = new BigInteger(digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(r.BundleSignatureHex, System.Globalization.NumberStyles.HexNumber);
        return BigInteger.ModPow(sig, e, n) == msg;
    }

    public static byte[] CanonicalJson(MultilingualRecipe r)
    {
        var stripped = r with { BundleHashBlake2b = "", BundleSignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(w, stripped, opts);
        }
        return ms.ToArray();
    }
}
