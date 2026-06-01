using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Receipts;

/// <summary>
/// RCOS-INFRA-2 — Per-subdomain invocation receipt
/// (Ns <c>cinema.rcos.receipts.subdomain</c>). Emitted by the
/// CinemaOS subdomain runner once per axis, once per real job.
/// Schema: <c>cinema.rcos.receipts.subdomain.v1</c>.
///
/// <para>
/// <see cref="Axis"/> is the subdomain folder name (Ccg/Cpf/Cvs/Eci/
/// Field/Music/Pcr/Reflect/Symbol/World). <see cref="Ns"/> is the
/// subdomain's reason-trace namespace (e.g. <c>cinema.world.tick</c>).
/// <see cref="OutputDigestBlake2b"/> is a deterministic Blake2b-256
/// hex of whatever the probe produced from the primitive call (or a
/// fingerprint if the primitive's output type does not expose a
/// canonical hash helper — <see cref="ProbeMode"/> says which).
/// </para>
/// </summary>
public sealed record CinemaOsSubdomainReceipt(
    string Schema,
    string JobId,
    string Axis,
    string Ns,
    int Order,
    string KernelTraceId,
    long Seed,
    string ProbeMode,
    string OutputDigestBlake2b,
    string Reason,
    string ExecutedAtUtcIso,
    string ContentHashBlake2b,
    string SignatureHex);

/// <summary>
/// RCOS-INFRA-2 — Signer for <see cref="CinemaOsSubdomainReceipt"/>.
/// Pure-static; mirrors <see cref="RecipeSigner"/> exactly so existing
/// verifier toolchains apply.
/// </summary>
public static class CinemaOsSubdomainReceiptSigner
{
    private const string Ns = "cinema.rcos.receipts.subdomain.sign";
    public const string Schema = "cinema.rcos.receipts.subdomain.v1";

    public static byte[] CanonicalJson(CinemaOsSubdomainReceipt receipt)
    {
        var stripped = receipt with { ContentHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static CinemaOsSubdomainReceipt Sign(CinemaOsSubdomainReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        if (receipt is null) throw new ArgumentNullException(nameof(receipt), Ns + ":receipt-null");
        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(CinemaOsSubdomainReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;
        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }
}
