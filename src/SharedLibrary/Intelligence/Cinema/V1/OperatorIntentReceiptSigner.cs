// Bharat Cinema OS - Phase B substrate. Signer for OperatorIntentReceipt.
// Mirrors CinemaOsRequestSigner / EnsEmotionalTensorSigner.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1;

public static class OperatorIntentReceiptSigner
{
    public const string Ns = "cinema.os.intent";

    public static OperatorIntentReceipt Assemble(
        string jobId,
        string operatorId,
        string intentSlug,
        CinemaOsRequest signedRequest,
        string utcIso)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(operatorId)) throw new InvalidOperationException(Reason("operator-id-empty"));
        if (string.IsNullOrWhiteSpace(intentSlug)) throw new InvalidOperationException(Reason("intent-slug-empty"));
        if (string.IsNullOrWhiteSpace(utcIso)) throw new InvalidOperationException(Reason("utc-empty"));
        if (string.IsNullOrEmpty(signedRequest.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (!string.Equals(jobId, signedRequest.JobId, StringComparison.Ordinal)) throw new InvalidOperationException(Reason("job-id-mismatch"));

        return new OperatorIntentReceipt(
            JobId: jobId,
            OperatorId: operatorId,
            IntentSlug: intentSlug,
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            ElectedFormat: signedRequest.OutputFormat,
            ElectedContract: signedRequest.ContractTag,
            UtcIso: utcIso,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(OperatorIntentReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static OperatorIntentReceipt Sign(OperatorIntentReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OperatorIntentReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
