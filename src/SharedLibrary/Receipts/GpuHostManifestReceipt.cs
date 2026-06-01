// P1.12 — Signed receipt that pins the Blender 5.1 + EEVEE-Next GPU
// host capability matrix. Mirrors TtsCoverageReceiptSigner /
// MotifAssetManifestReceiptSigner: canonical JSON + Blake2b-256 +
// textbook RSA. Reason-trace Ns: cinema.prelaunch.gpu-host.
// Schema tag: cinema.gpu-host.manifest.v1.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>
/// P1.12 — Signed pin of the GPU host capability surface. Axes are
/// sorted Ordinal by <see cref="GpuHostAxisEntry.Name"/> in canonical
/// JSON so reorder still verifies after re-sign.
/// </summary>
public sealed record GpuHostManifestReceipt(
    string Schema,
    int    AxisCount,
    IReadOnlyList<GpuHostAxisEntry> Axes,
    string PublishedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.gpu-host.manifest.v1";
}

/// <summary>P1.12 — one capability axis row in the signed receipt.</summary>
public sealed record GpuHostAxisEntry(
    string Name,
    string Value,
    string Source);

/// <summary>
/// P1.12 — Pure-static signer. Mirrors
/// <see cref="TtsCoverageReceiptSigner"/>.
/// </summary>
public static class GpuHostManifestReceiptSigner
{
    public const string Ns = "cinema.prelaunch.gpu-host";

    public static byte[] CanonicalJson(GpuHostManifestReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
            Axes               = receipt.Axes?
                .OrderBy(a => a.Name, StringComparer.Ordinal)
                .ToArray() ?? Array.Empty<GpuHostAxisEntry>(),
        };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy  = JsonNamingPolicy.CamelCase,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms,
            new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static GpuHostManifestReceipt Sign(
        GpuHostManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes   = CanonicalJson(receipt);
        var    hash    = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg    = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig    = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(GpuHostManifestReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))       return false;

        byte[] bytes   = CanonicalJson(receipt);
        var    hash    = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig         = BigInteger.Parse("0" + receipt.SignatureHex,
                                            NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered   = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }
}
