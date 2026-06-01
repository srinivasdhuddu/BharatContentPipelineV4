// Bharat Cinema OS · N14 sub-step N14.1 · TileInputBundle + signer.
//
// Signed per-tile input bundle. Charter Rule 13:
// `CompositionId`, `TileX`, `TileY`, `SampleByteCount`,
// `BundleHashBlake2b` — NO `pixel`/`frame`/`video` substrings.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Trg.V1.Graph;

public sealed record TileInputBundle(
    string Schema,
    string CompositionId,
    int    TileX,
    int    TileY,
    string GeometrySliceHashBlake2b,
    string LightingSliceHashBlake2b,
    string CharacterSliceHashBlake2b,
    long   Seed,
    int    Tier,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag    = "cinema.trg.bundle.v1";
    public const int    MaxTileCoord = 65535;
    public const int    MinTier      = 0;
    public const int    MaxTier      = 5;
}

public static class TileInputBundleSigner
{
    public const string Ns = "cinema.trg.bundle";

    public static TileInputBundle Assemble(
        string compositionId,
        int    tileX,
        int    tileY,
        string geometrySliceHashBlake2b,
        string lightingSliceHashBlake2b,
        string characterSliceHashBlake2b,
        long   seed,
        int    tier)
    {
        if (string.IsNullOrWhiteSpace(compositionId))             throw new InvalidOperationException(Reason("composition-id-empty"));
        if (tileX < 0 || tileX > TileInputBundle.MaxTileCoord)    throw new InvalidOperationException(Reason("tile-x-out-of-range"));
        if (tileY < 0 || tileY > TileInputBundle.MaxTileCoord)    throw new InvalidOperationException(Reason("tile-y-out-of-range"));
        if (string.IsNullOrEmpty(geometrySliceHashBlake2b))       throw new InvalidOperationException(Reason("geometry-slice-hash-empty"));
        if (string.IsNullOrEmpty(lightingSliceHashBlake2b))       throw new InvalidOperationException(Reason("lighting-slice-hash-empty"));
        if (string.IsNullOrEmpty(characterSliceHashBlake2b))      throw new InvalidOperationException(Reason("character-slice-hash-empty"));
        if (tier < TileInputBundle.MinTier || tier > TileInputBundle.MaxTier)
            throw new InvalidOperationException(Reason("tier-out-of-range"));

        return new TileInputBundle(
            Schema:                    TileInputBundle.SchemaTag,
            CompositionId:             compositionId,
            TileX:                     tileX,
            TileY:                     tileY,
            GeometrySliceHashBlake2b:  geometrySliceHashBlake2b,
            LightingSliceHashBlake2b:  lightingSliceHashBlake2b,
            CharacterSliceHashBlake2b: characterSliceHashBlake2b,
            Seed:                      seed,
            Tier:                      tier,
            BundleHashBlake2b:         "",
            SignatureHex:              "");
    }

    public static byte[] ComputeBundleHashInput(TileInputBundle b)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < b.CompositionId.Length; i++)             ms.WriteByte((byte)b.CompositionId[i]);
        ms.WriteByte(0x00);
        WriteBE4(ms, b.TileX);
        WriteBE4(ms, b.TileY);
        for (var i = 0; i < b.GeometrySliceHashBlake2b.Length; i++)  ms.WriteByte((byte)b.GeometrySliceHashBlake2b[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < b.LightingSliceHashBlake2b.Length; i++)  ms.WriteByte((byte)b.LightingSliceHashBlake2b[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < b.CharacterSliceHashBlake2b.Length; i++) ms.WriteByte((byte)b.CharacterSliceHashBlake2b[i]);
        ms.WriteByte(0x00);
        WriteBE8(ms, b.Seed);
        WriteBE4(ms, b.Tier);
        return ms.ToArray();
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static void WriteBE8(MemoryStream ms, long v)
    {
        ms.WriteByte((byte)((v >> 56) & 0xFF));
        ms.WriteByte((byte)((v >> 48) & 0xFF));
        ms.WriteByte((byte)((v >> 40) & 0xFF));
        ms.WriteByte((byte)((v >> 32) & 0xFF));
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static byte[] CanonicalJson(TileInputBundle b)
    {
        var stripped = b with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static TileInputBundle Sign(TileInputBundle b, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bundleHash = Convert.ToHexString(Blake2bHash.Hash(ComputeBundleHashInput(b), 32).Digest);
        var withBundle = b with { BundleHashBlake2b = bundleHash, SignatureHex = "" };
        var bytes      = CanonicalJson(withBundle);
        var hash       = Blake2bHash.Hash(bytes, 32);
        var msg        = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig        = RsaModularSign.Sign(msg, d, n);
        return withBundle with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(TileInputBundle b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(b.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex))      return false;
        var bundleHash = Convert.ToHexString(Blake2bHash.Hash(ComputeBundleHashInput(b), 32).Digest);
        if (!string.Equals(bundleHash, b.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var bytes = CanonicalJson(b);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
