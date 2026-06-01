// Cinema OS — Asset Bible service.
// File-backed catalog; persists to <root>\bible.json. Thread-safe via SemaphoreSlim.

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SharedLibrary.AssetBible;

public sealed class AssetBibleOptions
{
    /// <summary>Root folder. Default: C:\BharatPipeline\assets</summary>
    public string Root { get; set; } = @"C:\BharatPipeline\assets";
}

public sealed class AssetBibleService : IAssetBible
{
    private const int CurrentVersion = 1;
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly AssetBibleOptions _opts;
    private readonly ILogger<AssetBibleService> _log;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public AssetBibleService(IOptions<AssetBibleOptions> opts, ILogger<AssetBibleService> log)
    {
        _opts = opts.Value;
        _log = log;
    }

    private string ManifestPath => Path.Combine(_opts.Root, "bible.json");

    public async Task RegisterCharacterAsync(CharacterAsset asset, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var snap = await LoadAsync(ct).ConfigureAwait(false);
            var chars = snap.Characters.Where(c => c.Id != asset.Id).Append(asset)
                .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
            await SaveAsync(snap with { Characters = chars, UpdatedUtc = DateTimeOffset.UtcNow }, ct)
                .ConfigureAwait(false);
            _log.LogInformation("AssetBible: registered character {Id}", asset.Id);
        }
        finally { _gate.Release(); }
    }

    public async Task RegisterEnvironmentAsync(EnvironmentAsset asset, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var snap = await LoadAsync(ct).ConfigureAwait(false);
            var envs = snap.Environments.Where(e => e.Id != asset.Id).Append(asset)
                .OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
            await SaveAsync(snap with { Environments = envs, UpdatedUtc = DateTimeOffset.UtcNow }, ct)
                .ConfigureAwait(false);
            _log.LogInformation("AssetBible: registered environment {Id}", asset.Id);
        }
        finally { _gate.Release(); }
    }

    public async Task<CharacterAsset?> GetCharacterAsync(string id, CancellationToken ct)
    {
        var snap = await ListAllAsync(ct).ConfigureAwait(false);
        return snap.Characters.FirstOrDefault(c => c.Id == id);
    }

    public async Task<EnvironmentAsset?> GetEnvironmentAsync(string id, CancellationToken ct)
    {
        var snap = await ListAllAsync(ct).ConfigureAwait(false);
        return snap.Environments.FirstOrDefault(e => e.Id == id);
    }

    public async Task<AssetBibleSnapshot> ListAllAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try { return await LoadAsync(ct).ConfigureAwait(false); }
        finally { _gate.Release(); }
    }

    private async Task<AssetBibleSnapshot> LoadAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(_opts.Root);
        if (!File.Exists(ManifestPath))
        {
            return new AssetBibleSnapshot(
                CurrentVersion, DateTimeOffset.UtcNow,
                Array.Empty<CharacterAsset>(), Array.Empty<EnvironmentAsset>());
        }
        await using var fs = File.OpenRead(ManifestPath);
        var snap = await JsonSerializer.DeserializeAsync<AssetBibleSnapshot>(fs, Json, ct)
            .ConfigureAwait(false);
        return snap ?? new AssetBibleSnapshot(
            CurrentVersion, DateTimeOffset.UtcNow,
            Array.Empty<CharacterAsset>(), Array.Empty<EnvironmentAsset>());
    }

    private async Task SaveAsync(AssetBibleSnapshot snap, CancellationToken ct)
    {
        Directory.CreateDirectory(_opts.Root);
        var tmp = ManifestPath + ".tmp";
        await using (var fs = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(fs, snap, Json, ct).ConfigureAwait(false);
        }
        File.Move(tmp, ManifestPath, overwrite: true);
    }
}
