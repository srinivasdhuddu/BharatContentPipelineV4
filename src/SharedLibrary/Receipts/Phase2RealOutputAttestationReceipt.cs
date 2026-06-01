// P2.12 Addendum — Signed real-output attestation manifest.
// Carries operator-supplied (storyId, mp4 bytes, Blake2b hex) for
// the 13 stories that close Phase 2 DoD-#2. Same RSA + Blake2b
// pattern as the rest of the phase-2 signed receipts.
// Reason-trace Ns: cinema.phase2.real-output-attestation.
// Schema tag:    cinema.phase-2.real-output-attestation.v1.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>One signed attestation row.</summary>
public sealed record Phase2RealOutputAttestationRow(
    string StoryId,
    string FinalMp4RelPath,
    long   FinalMp4Bytes,
    string FinalMp4Blake2bHex);

/// <summary>P2.12 Addendum — Signed manifest.</summary>
public sealed record Phase2RealOutputAttestationReceipt(
    string                                       Schema,
    int                                          RowCount,
    ImmutableArray<Phase2RealOutputAttestationRow> Rows,
    string                                       RowsCanonical,
    string                                       AttestationHashHex,
    string                                       ParentAcceptanceHashHex,
    string                                       GeneratedAtUtcIso,
    string                                       OperatorId,
    string                                       BlenderVersion,
    string                                       FfmpegVersion,
    string                                       HostMachineLabel,
    string                                       ContentHashBlake2b,
    string                                       SignatureHex)
{
    public const string SchemaTag = "cinema.phase-2.real-output-attestation.v1";
}

/// <summary>P2.12 Addendum — Pure-static signer.</summary>
public static class Phase2RealOutputAttestationReceiptSigner
{
    public const string Ns = "cinema.phase2.real-output-attestation";

    public static byte[] CanonicalJson(Phase2RealOutputAttestationReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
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

    public static Phase2RealOutputAttestationReceipt Sign(
        Phase2RealOutputAttestationReceipt receipt,
        BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes   = CanonicalJson(receipt);
        var    hash    = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with
        {
            ContentHashBlake2b = hashHex,
            SignatureHex       = sigHex,
        };
    }

    public static bool Verify(
        Phase2RealOutputAttestationReceipt receipt,
        BigInteger eExp, BigInteger n)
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
