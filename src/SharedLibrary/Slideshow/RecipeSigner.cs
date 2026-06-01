using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 1.10 — canonical recipe serializer + signer.
///
/// CanonicalJson(): produces deterministic JSON bytes (UTF-8, no BOM,
/// stable property order, invariant culture, no whitespace) from a
/// SlideshowRecipe stripped of its hash + signature fields. Two runs of
/// the same job MUST produce byte-equal canonical JSON.
///
/// Sign(): computes Blake2b-256 over the canonical bytes and signs the
/// digest with the textbook RSA primitive (RsaModularSign). The recipe
/// returned has ContentHashBlake2b + SignatureHex populated.
/// </summary>
public static class RecipeSigner
{
    public static byte[] CanonicalJson(SlideshowRecipe recipe)
    {
        // Strip hash/signature so signing is over the rest.
        var stripped = recipe with { ContentHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict,
        };
        // Force invariant culture via custom converter not required: System.Text.Json
        // already uses invariant. Ensure no environment-dependent floats:
        // doubles already round-trip with "R" by default in JSON serializer.
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static SlideshowRecipe Sign(SlideshowRecipe recipe, BigInteger d, BigInteger e, BigInteger n)
    {
        byte[] bytes = CanonicalJson(recipe);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        // Reduce digest to a BigInteger < n for the textbook RSA primitive.
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return recipe with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(SlideshowRecipe recipe, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(recipe.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(recipe.SignatureHex)) return false;
        byte[] bytes = CanonicalJson(recipe);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, recipe.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + recipe.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }
}
