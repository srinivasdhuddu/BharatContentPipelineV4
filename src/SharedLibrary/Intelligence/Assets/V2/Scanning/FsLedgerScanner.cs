// AL2 — FS ledger scanner.
//
// Walks the asset library root, parses every file via AssetPathContract,
// computes SHA-256, and emits a deterministic ledger JSON.
//
// Determinism contract:
//   • Entries sorted by (Kind asc, Name asc, Bcp47 asc, Revision asc, FileName asc) — all ordinal.
//   • CreatedUtc is caller-supplied (tests pass the charter fixed-fixture UTC; live runs pass DateTime.UtcNow).
//   • RootPath stored as forward-slash form for cross-OS byte-equality.
//
// Reason-trace Ns="asset.fs.scanner".

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharedLibrary.Intelligence.Assets.V2.Scanning;

/// <summary>One row of the FS ledger.  Sealed record · primary-ctor only.</summary>
public sealed record FsLedgerEntry(
    AssetKind3D Kind,
    string Name,
    string Bcp47,
    string NativityFamilyPath,
    int Revision,
    string FileName,
    string RelativePath,        // forward-slash, relative to root
    string Sha256,
    long SizeBytes);

/// <summary>The ledger document persisted to <c>{root}/_registry/ledger.json</c>.</summary>
public sealed record FsLedgerV1(
    int LedgerVersion,
    DateTime ScannedUtc,
    string RootPathForwardSlash,
    int EntryCount,
    IReadOnlyList<FsLedgerEntry> Entries);

/// <summary>
/// One file the scanner could not parse via <see cref="AssetPathContract"/>.
/// Surfaced as a separate list so misplaced files fail loudly instead of being silently dropped.
/// </summary>
public sealed record FsLedgerSkipped(string AbsolutePath, string Reason);

/// <summary>Pure-static FS scanner.  Reason-trace Ns="asset.fs.scanner".</summary>
public static class FsLedgerScanner
{
    private const string Ns = "asset.fs.scanner";

    /// <summary>Folder name reserved at the asset root for ledger + embeddings.  Skipped during scan.</summary>
    public const string RegistryFolderName = "_registry";

    /// <summary>The ledger file path under the registry folder.</summary>
    public static string LedgerFilePath(string root) =>
        Path.Combine(root, RegistryFolderName, "ledger.json");

    /// <summary>
    /// Walk <paramref name="root"/>, parse each file via <see cref="AssetPathContract"/>,
    /// compute SHA-256 + size, and return a deterministic ledger.
    /// </summary>
    /// <param name="root">Absolute asset library root (e.g. <c>C:\BharatPipeline\assets</c>).</param>
    /// <param name="scannedUtc">Caller-supplied UTC timestamp (fixed for fixtures).</param>
    public static (FsLedgerV1 Ledger, IReadOnlyList<FsLedgerSkipped> Skipped) Scan(
        string root, DateTime scannedUtc)
    {
        if (string.IsNullOrWhiteSpace(root))
            throw new ArgumentException($"{Ns}: root is null/whitespace", nameof(root));
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"{Ns}: root not found '{root}'");

        var entries = new List<FsLedgerEntry>();
        var skipped = new List<FsLedgerSkipped>();

        foreach (var abs in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            // Skip anything under the registry folder (ledger.json + embeddings cache).
            var rel = Path.GetRelativePath(root, abs);
            var firstSeg = rel.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, 2)[0];
            if (string.Equals(firstSeg, RegistryFolderName, StringComparison.OrdinalIgnoreCase))
                continue;

            // meta.json is a sidecar — not an asset binary.  Skipped from ledger entries
            // (it is read separately by the registrar in AL6).
            if (string.Equals(Path.GetFileName(abs), "meta.json", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!AssetPathContract.TryParseFromPath(root, abs, out var parts) || parts is null)
            {
                skipped.Add(new FsLedgerSkipped(abs, $"{Ns}: path does not match AssetPathContract"));
                continue;
            }

            var sha   = Sha256OfFile(abs);
            var size  = new FileInfo(abs).Length;
            var rel2  = ToForwardSlash(Path.GetRelativePath(root, abs));

            entries.Add(new FsLedgerEntry(
                Kind: parts.Kind,
                Name: parts.Name,
                Bcp47: parts.Bcp47,
                NativityFamilyPath: parts.NativityFamilyPath,
                Revision: parts.Revision,
                FileName: parts.FileName,
                RelativePath: rel2,
                Sha256: sha,
                SizeBytes: size));
        }

        // Deterministic sort.
        var sorted = entries
            .OrderBy(e => (int)e.Kind)
            .ThenBy(e => e.Name, StringComparer.Ordinal)
            .ThenBy(e => e.Bcp47, StringComparer.Ordinal)
            .ThenBy(e => e.Revision)
            .ThenBy(e => e.FileName, StringComparer.Ordinal)
            .ToList();

        var ledger = new FsLedgerV1(
            LedgerVersion: 1,
            ScannedUtc: DateTime.SpecifyKind(scannedUtc, DateTimeKind.Utc),
            RootPathForwardSlash: ToForwardSlash(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))),
            EntryCount: sorted.Count,
            Entries: sorted);

        return (ledger, skipped);
    }

    /// <summary>
    /// JSON serialisation options used by <see cref="ToCanonicalJson"/>.  Indented + camelCase + no escaping —
    /// chosen to be deterministic byte-for-byte across runs / OSes.
    /// </summary>
    public static readonly JsonSerializerOptions CanonicalJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Serialise <paramref name="ledger"/> to canonical UTF-8 JSON bytes.
    /// Two scans of the same tree produce byte-identical output.
    /// </summary>
    public static byte[] ToCanonicalJson(FsLedgerV1 ledger)
    {
        var json = JsonSerializer.Serialize(ledger, CanonicalJsonOptions);
        // Force LF line endings for cross-OS determinism.
        json = json.Replace("\r\n", "\n");
        return System.Text.Encoding.UTF8.GetBytes(json);
    }

    private static string Sha256OfFile(string path)
    {
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(path);
        var hash = sha.ComputeHash(fs);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string ToForwardSlash(string p) => p.Replace('\\', '/');
}
