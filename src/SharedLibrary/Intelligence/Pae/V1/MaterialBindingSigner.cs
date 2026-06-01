// Bharat Cinema OS - MaterialLibrary §3.2.
//
// Canonical JSON -> Blake2b-256 -> textbook RSA. Mirrors
// AssetManifestSigner exactly. The binding cross-references the
// originating AssetRequest by its hash and a locked
// MaterialPacketId; the resolved recipe hash is bound at sign time
// from MaterialLibrary.RecipeHash so the binding is independent of
// any later mutation of the recipe table (which itself never
// mutates by charter).
//
// Reason-trace Ns = "rcos.mat.binding".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1;

public static class MaterialBindingSigner
{
    public const string Ns = "rcos.mat.binding";

    public static MaterialBinding Assemble(
        string requestHashBlake2b,
        MaterialPacketId packetId,
        string utcIso)
    {
        if (string.IsNullOrEmpty(requestHashBlake2b))
            throw new InvalidOperationException(
                $"{Ns}|refused|reason=request-hash-empty");
        if (string.IsNullOrEmpty(utcIso))
            throw new InvalidOperationException(
                $"{Ns}|refused|reason=utc-empty");

        var recipe = MaterialLibrary.Resolve(packetId);
        var recipeHash = MaterialLibrary.RecipeHash(packetId);
        return new MaterialBinding(
            RequestHashBlake2b: requestHashBlake2b,
            PacketId: packetId,
            PacketName: recipe.Name,
            RecipeHashBlake2b: recipeHash,
            CreatedUtcIso: utcIso,
            BindingHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(MaterialBinding b)
    {
        var stripped = b with { BindingHashBlake2b = "", SignatureHex = "" };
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

    public static MaterialBinding Sign(
        MaterialBinding b, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return b with
        {
            BindingHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MaterialBinding b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(b.BindingHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex)) return false;
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(
                Convert.ToHexString(hash.Digest),
                b.BindingHashBlake2b,
                StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse(
                "0" + b.SignatureHex,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }
}
