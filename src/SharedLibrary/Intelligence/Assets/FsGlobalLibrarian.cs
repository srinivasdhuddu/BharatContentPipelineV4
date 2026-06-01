// AI.6 — FsGlobalLibrarian (filesystem + in-memory registry; SQL-backed at AI.x+).
//
// Writes to bharat_media/assets/{kind}/{name}/v{n}/ and tracks rows in an
// IAssetRegistryStore (in-memory cold-start; AssetIntelligenceService binds
// the EF-backed variant via AiDbContext).
//
// BGM is the registry-skip exception: RegisterAsync returns null for AssetKind.Bgm
// so the BGM pool stays read-only.

using SharedLibrary.Contracts.Asset.V1;

namespace SharedLibrary.Intelligence.Assets;

/// <summary>
/// Storage seam — separates the durable registry table from the filesystem write.
/// Cold-start uses <see cref="InMemoryAssetRegistryStore"/>; AssetIntelligenceService
/// wires <c>EfAssetRegistryStore</c> at AI.0.
/// </summary>
public interface IAssetRegistryStore
{
    Task<AssetRegistryEntry?> FindByKeyAsync(
        AssetKind kind, string name, string nativity, string styleHash, CancellationToken ct);

    Task<int> NextVersionAsync(AssetKind kind, string name, CancellationToken ct);

    Task InsertAsync(AssetRegistryEntry entry, CancellationToken ct);
}

public sealed class InMemoryAssetRegistryStore : IAssetRegistryStore
{
    private readonly Dictionary<string, AssetRegistryEntry> _byKey  = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int>                _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    private static string Key(AssetKind kind, string name, string nativity, string styleHash)
        => $"{kind}:{name}:{nativity}:{styleHash}";

    public Task<AssetRegistryEntry?> FindByKeyAsync(
        AssetKind kind, string name, string nativity, string styleHash, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byKey.TryGetValue(Key(kind, name, nativity, styleHash), out var e) ? e : null);
    }

    public Task<int> NextVersionAsync(AssetKind kind, string name, CancellationToken ct)
    {
        var nameKey = $"{kind}:{name}";
        lock (_gate)
        {
            _byName.TryGetValue(nameKey, out var current);
            return Task.FromResult(current + 1);
        }
    }

    public Task InsertAsync(AssetRegistryEntry entry, CancellationToken ct)
    {
        var nameKey = $"{entry.Kind}:{entry.Name}";
        var fullKey = Key(entry.Kind, entry.Name, entry.Nativity, entry.StyleHash);
        lock (_gate)
        {
            _byKey[fullKey]  = entry;
            _byName[nameKey] = entry.Version;
        }
        return Task.CompletedTask;
    }
}

public sealed class FsGlobalLibrarian(IAssetRegistryStore store, string mediaRoot) : IGlobalLibrarian
{
    private readonly IAssetRegistryStore _store     = store;
    private readonly string              _mediaRoot = Path.GetFullPath(mediaRoot);

    public Task<AssetRegistryEntry?> FindByKeyAsync(
        AssetKind kind, string name, string nativity, string styleHash, CancellationToken ct)
        => _store.FindByKeyAsync(kind, name, nativity, styleHash, ct);

    public async Task<AssetRegistryEntry?> RegisterAsync(
        AssetKind kind,
        string name,
        string nativity,
        string styleHash,
        string sourceAbsolutePath,
        CancellationToken ct)
    {
        // BGM lives in the licensed pool — never promoted from a job (tracker §3.2 #4).
        if (kind == AssetKind.Bgm) return null;

        if (!File.Exists(sourceAbsolutePath))
            throw new FileNotFoundException($"Source asset not found: {sourceAbsolutePath}");

        // Idempotency: if an exact-key entry exists, return it (caller raced).
        var existing = await _store.FindByKeyAsync(kind, name, nativity, styleHash, ct).ConfigureAwait(false);
        if (existing is not null) return existing;

        var version  = await _store.NextVersionAsync(kind, name, ct).ConfigureAwait(false);
        var kindFolder = kind.ToString().ToLowerInvariant() + "s";   // characters/backgrounds/props/voices/others
        var ext        = Path.GetExtension(sourceAbsolutePath);
        var relative   = Path.Combine(kindFolder, name, $"v{version}", "primary" + ext)
                             .Replace('\\', '/');
        var absolute   = Path.Combine(_mediaRoot, "assets", relative);

        Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
        File.Copy(sourceAbsolutePath, absolute, overwrite: false);

        var entry = new AssetRegistryEntry(
            Id:                 Guid.NewGuid(),
            Kind:               kind,
            Name:               name,
            Version:            version,
            Nativity:           nativity,
            StyleHash:          styleHash,
            ClipEmbeddingJson:  null,    // populated at MLN.1
            QualityScore:       null,    // populated at MLN.1
            RelativePath:       relative,
            CreatedAtUtc:       DateTime.UtcNow);

        await _store.InsertAsync(entry, ct).ConfigureAwait(false);
        return entry;
    }
}
