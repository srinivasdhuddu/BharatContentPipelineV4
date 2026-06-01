// P1.9 — Signed attestation that an operator-side backup ran and
// verified. Mirrors ModerationRejectReceiptSigner exactly: canonical
// JSON + Blake2b-256 + textbook RSA. Reason-trace Ns:
// cinema.prelaunch.backupdr. Schema tag: cinema.backup.attestation.v1.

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
/// P1.9 — Signed receipt produced by the operator-side backup script
/// when a Scenario A/B/C/D backup completes (per
/// <c>docs/runbooks/BACKUP_DR_RUNBOOK.md</c>). Stored alongside the
/// archive so the backup-ran claim is replayable + tamper-evident.
/// </summary>
public sealed record BackupAttestationReceipt(
    string Schema,
    string Scenario,
    string DatabaseName,
    IReadOnlyList<string> Volumes,
    IReadOnlyList<string> ArchiveHashesBlake2b,
    long   RestoreElapsedSeconds,
    string CompletedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.backup.attestation.v1";
}

/// <summary>
/// P1.9 — Pure-static signer for <see cref="BackupAttestationReceipt"/>.
/// Mirrors <see cref="ModerationRejectReceiptSigner"/>.
/// </summary>
public static class BackupAttestationReceiptSigner
{
    public const string Ns = "cinema.prelaunch.backupdr";

    public static byte[] CanonicalJson(BackupAttestationReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
            // Pin list order so the canonical form is stable
            // regardless of how the operator script collected them.
            Volumes              = receipt.Volumes?.OrderBy(v => v, StringComparer.Ordinal).ToArray()
                                   ?? Array.Empty<string>(),
            ArchiveHashesBlake2b = receipt.ArchiveHashesBlake2b?.OrderBy(h => h, StringComparer.Ordinal).ToArray()
                                   ?? Array.Empty<string>(),
        };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy  = JsonNamingPolicy.CamelCase,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static BackupAttestationReceipt Sign(
        BackupAttestationReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes = CanonicalJson(receipt);
        var    hash  = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(BackupAttestationReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))       return false;

        byte[] bytes = CanonicalJson(receipt);
        var    hash  = Blake2bHash.Hash(bytes, 32);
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
