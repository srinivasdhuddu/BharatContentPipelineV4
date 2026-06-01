// P1.10 — Filesystem-backed resolver. Reads
// assets/bgm/motifs/manifest.json from disk, parses into
// MotifAssetManifest, and serves resolution requests.
// Reason-trace Ns: cinema.prelaunch.motif-library.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharedLibrary.MotifAssets;

/// <summary>
/// P1.10 — Production binding for <see cref="IMotifAssetResolver"/>.
/// Reads a real <see cref="MotifAssetManifest"/> from disk; does NOT
/// touch audio bytes (caller's job).
/// </summary>
public sealed class FileSystemMotifAssetResolver : IMotifAssetResolver
{
    public const string Ns        = "cinema.prelaunch.motif-library";
    public const string SourceTag = "filesystem";

    private readonly MotifAssetManifest _manifest;
    private readonly Dictionary<string, MotifAssetEntry> _byId;

    public FileSystemMotifAssetResolver(MotifAssetManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        _manifest = manifest;
        _byId     = manifest.Entries
            .Where(e => !string.IsNullOrEmpty(e.MotifId))
            .ToDictionary(e => e.MotifId, StringComparer.Ordinal);
    }

    public MotifAssetEntry? TryResolve(string motifId)
    {
        if (string.IsNullOrWhiteSpace(motifId)) return null;
        return _byId.TryGetValue(motifId, out var entry) ? entry : null;
    }

    public IReadOnlyList<string> ListMissing()
    {
        var missing = new List<string>();
        foreach (var id in MotifAssetManifest.CanonicalMotifIds)
        {
            if (!_byId.ContainsKey(id)) missing.Add(id);
        }
        return missing;
    }

    /// <summary>Load a manifest from <paramref name="path"/>.</summary>
    public static MotifAssetManifest LoadManifest(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException($"{Ns}|manifest-path|empty", nameof(path));
        if (!File.Exists(path))
            throw new FileNotFoundException($"{Ns}|manifest-missing|{path}", path);

        var json = File.ReadAllText(path);
        var opts = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling              = JsonNumberHandling.AllowReadingFromString,
        };
        var manifest = JsonSerializer.Deserialize<MotifAssetManifest>(json, opts)
            ?? throw new InvalidOperationException($"{Ns}|manifest-parse-failed|{path}");
        return manifest;
    }
}
