// Bharat Cinema OS · N11 sub-step N11.4 · BpfIntermediate + signer.
//
// Signed cinema-intermediate descriptor. Charter Rule 13: NO
// `pixel`/`frame`/`video` substring on any property name. Uses
// `IntensitySamples*`, `Layer*`, `Tile*`, `Channel*`.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public sealed record BpfIntermediate(
    string Schema,
    string LayerName,
    int    Width,
    int    Height,
    int    ChannelCount,
    int    TileColumnCount,
    int    TileRowCount,
    string IntensitySamplesHashBlake2b,
    string ReasonTraceBlockHashBlake2b,
    string ProvenanceClaimHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bpf.intermediate.v1";
}

public static class BpfIntermediateSigner
{
    public const string Ns = "cinema.bpf.intermediate";

    public static BpfIntermediate Assemble(
        string layerName,
        int    width,
        int    height,
        int    channelCount,
        int    tileColumnCount,
        int    tileRowCount,
        string intensitySamplesHashBlake2b,
        string reasonTraceBlockHashBlake2b,
        string provenanceClaimHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(layerName))                          throw new InvalidOperationException(Reason("layer-name-empty"));
        if (width <= 0)                                                    throw new InvalidOperationException(Reason("width-non-positive"));
        if (height <= 0)                                                   throw new InvalidOperationException(Reason("height-non-positive"));
        if (channelCount <= 0)                                             throw new InvalidOperationException(Reason("channel-count-non-positive"));
        if (tileColumnCount <= 0)                                          throw new InvalidOperationException(Reason("tile-column-count-non-positive"));
        if (tileRowCount <= 0)                                             throw new InvalidOperationException(Reason("tile-row-count-non-positive"));
        if (string.IsNullOrEmpty(intensitySamplesHashBlake2b))             throw new InvalidOperationException(Reason("intensity-samples-hash-empty"));
        if (string.IsNullOrEmpty(reasonTraceBlockHashBlake2b))             throw new InvalidOperationException(Reason("reason-trace-block-hash-empty"));
        if (string.IsNullOrEmpty(provenanceClaimHashBlake2b))              throw new InvalidOperationException(Reason("provenance-claim-hash-empty"));

        return new BpfIntermediate(
            Schema:                      BpfIntermediate.SchemaTag,
            LayerName:                   layerName,
            Width:                       width,
            Height:                      height,
            ChannelCount:                channelCount,
            TileColumnCount:             tileColumnCount,
            TileRowCount:                tileRowCount,
            IntensitySamplesHashBlake2b: intensitySamplesHashBlake2b,
            ReasonTraceBlockHashBlake2b: reasonTraceBlockHashBlake2b,
            ProvenanceClaimHashBlake2b:  provenanceClaimHashBlake2b,
            BundleHashBlake2b:           "",
            SignatureHex:                "");
    }

    public static byte[] ComputeBundleHashInput(BpfIntermediate b)
    {
        // Canonical concat per locked plan N11.4.
        using var ms = new MemoryStream();
        WriteAsciiHex(ms, b.IntensitySamplesHashBlake2b);
        ms.WriteByte(0x00);
        WriteAsciiHex(ms, b.ReasonTraceBlockHashBlake2b);
        ms.WriteByte(0x00);
        WriteAsciiHex(ms, b.ProvenanceClaimHashBlake2b);
        ms.WriteByte(0x00);
        WriteAscii(ms, b.LayerName);
        ms.WriteByte(0x00);
        WriteBE4(ms, b.Width);
        WriteBE4(ms, b.Height);
        WriteBE4(ms, b.ChannelCount);
        WriteBE4(ms, b.TileColumnCount);
        WriteBE4(ms, b.TileRowCount);
        return ms.ToArray();
    }

    private static void WriteAsciiHex(MemoryStream ms, string s)
    {
        for (var i = 0; i < s.Length; i++) ms.WriteByte((byte)s[i]);
    }

    private static void WriteAscii(MemoryStream ms, string s)
    {
        for (var i = 0; i < s.Length; i++) ms.WriteByte((byte)s[i]);
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static byte[] CanonicalJson(BpfIntermediate b)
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

    public static BpfIntermediate Sign(BpfIntermediate b, BigInteger d, BigInteger eExp, BigInteger n)
    {
        // Recompute BundleHash deterministically from the canonical input bytes
        // (independent of JSON formatting variability).
        var bundleInput = ComputeBundleHashInput(b);
        var bundleHash  = Blake2bHash.Hash(bundleInput, 32);
        var withBundle  = b with
        {
            BundleHashBlake2b = Convert.ToHexString(bundleHash.Digest),
            SignatureHex     = "",
        };
        var bytes = CanonicalJson(withBundle);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return withBundle with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(BpfIntermediate b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(b.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex))      return false;
        // Verify BundleHash matches recomputed canonical input.
        var bundleInput = ComputeBundleHashInput(b);
        var bundleHash  = Blake2bHash.Hash(bundleInput, 32);
        if (!string.Equals(Convert.ToHexString(bundleHash.Digest), b.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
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
