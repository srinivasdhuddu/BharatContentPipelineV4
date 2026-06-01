// Bharat Cinema OS · E6.A4a — Asset ingest pipeline (deterministic half).
//
// Given on-disk bytes (no network), compute sha → build dedup key →
// build signed AssetLedgerEntry → write <file>.ingest.json sidecar →
// return AssetImportReceipt. Pure-static; A4b adds a live CC0
// downloader behind RUN_ASSET_INGEST_LIVE=1.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Assets.V2.Dedup;
using SharedLibrary.Intelligence.Assets.V2.Ledger;

namespace SharedLibrary.Intelligence.Assets.V2.Ingest;

public static class AssetIngestPipeline
{
    public const string Ns = "cinema.assets.real.ingest";
    public const string SidecarSuffix = ".ingest.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
    };

    public static string SidecarPath(string assetPath)
    {
        ArgumentNullException.ThrowIfNull(assetPath);
        return assetPath + SidecarSuffix;
    }

    /// <summary>
    /// Ingest an on-disk asset: compute sha, build signed ledger
    /// entry, write sidecar. Pure-deterministic for given bytes +
    /// metadata + key triple.
    /// </summary>
    public static AssetImportReceipt Ingest(
        string filePath,
        AssetKind3D kind,
        string sourceUri,
        string licenseTag,
        BigInteger d,
        BigInteger e,
        BigInteger n,
        bool overwriteSidecar = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(licenseTag);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"{Ns}|file-missing|path={filePath}", filePath);
        }

        var sha = AssetContentHash.ComputeSha256Hex(filePath);
        var key = AssetDedupKey.Build(kind, sha);
        var size = new FileInfo(filePath).Length;

        var unsigned = new AssetLedgerEntry(
            Schema: AssetLedgerEntry.SchemaTag,
            DedupKey: key,
            Kind: kind,
            ContentSha256Hex: sha,
            SourceUri: sourceUri,
            LicenseTag: licenseTag,
            SizeBytes: size,
            ContentHashBlake2b: "",
            SignatureHex: "",
            Reason: $"{Ns}|key={key}|license={licenseTag}");

        var signed = AssetLedgerSigner.Sign(unsigned, d, e, n);

        var sidecar = SidecarPath(filePath);
        var receipt = new AssetImportReceipt(
            Schema: AssetImportReceipt.SchemaTag,
            FilePath: filePath,
            SidecarPath: sidecar,
            LedgerEntry: signed,
            Reason: $"{Ns}|ingested|sha={sha}");

        WriteSidecar(receipt, overwriteSidecar);
        return receipt;
    }

    /// <summary>Write the sidecar JSON for a receipt.</summary>
    public static void WriteSidecar(AssetImportReceipt receipt, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.LedgerEntry.SignatureHex))
        {
            throw new InvalidOperationException($"{Ns}|cannot-write-unsigned|key={receipt.LedgerEntry.DedupKey}");
        }
        if (File.Exists(receipt.SidecarPath) && !overwrite)
        {
            throw new IOException($"{Ns}|sidecar-exists|path={receipt.SidecarPath}");
        }
        var json = JsonSerializer.Serialize(receipt, SerializerOptions);
        File.WriteAllText(receipt.SidecarPath, json);
    }

    /// <summary>Read a previously-written sidecar.</summary>
    public static AssetImportReceipt ReadSidecar(string assetPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetPath);
        var sidecar = SidecarPath(assetPath);
        if (!File.Exists(sidecar))
        {
            throw new FileNotFoundException($"{Ns}|sidecar-missing|path={sidecar}", sidecar);
        }
        var json = File.ReadAllText(sidecar);
        return JsonSerializer.Deserialize<AssetImportReceipt>(json, SerializerOptions)
            ?? throw new InvalidOperationException($"{Ns}|sidecar-deserialize-null|path={sidecar}");
    }

    /// <summary>
    /// Verify a previously-ingested asset end-to-end: re-hash the
    /// bytes on disk + Verify the signed ledger entry under (e,n).
    /// Returns false on any tamper of bytes, sidecar JSON, or sig.
    /// </summary>
    public static bool Verify(string assetPath, BigInteger eExp, BigInteger n)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetPath);
        if (!File.Exists(assetPath)) return false;
        AssetImportReceipt receipt;
        try
        {
            receipt = ReadSidecar(assetPath);
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        var sha = AssetContentHash.ComputeSha256Hex(assetPath);
        if (!string.Equals(sha, receipt.LedgerEntry.ContentSha256Hex, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return AssetLedgerSigner.Verify(receipt.LedgerEntry, eExp, n);
    }
}
