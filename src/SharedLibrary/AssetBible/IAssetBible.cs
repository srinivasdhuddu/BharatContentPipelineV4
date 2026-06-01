// Cinema OS — Asset Bible.
// Single registry of every reusable asset: characters, environments, animations,
// voices, styles, props, mattes, sfx. The bible is the catalog; on-disk files at
// C:\BharatPipeline\assets\ are the storage. Persists to bible.json at the root.

namespace SharedLibrary.AssetBible;

/// <summary>The catalog over the on-disk asset library.</summary>
public interface IAssetBible
{
    /// <summary>Register or update a character bundle (refs, lora, instant_id, rig, animations, voice).</summary>
    Task RegisterCharacterAsync(CharacterAsset asset, CancellationToken ct);

    /// <summary>Register or update an environment template.</summary>
    Task RegisterEnvironmentAsync(EnvironmentAsset asset, CancellationToken ct);

    /// <summary>Lookup by stable id. Null if absent.</summary>
    Task<CharacterAsset?> GetCharacterAsync(string id, CancellationToken ct);
    Task<EnvironmentAsset?> GetEnvironmentAsync(string id, CancellationToken ct);

    /// <summary>Snapshot of all registered assets (for UX listings, planning, provenance).</summary>
    Task<AssetBibleSnapshot> ListAllAsync(CancellationToken ct);
}

public sealed record CharacterAsset(
    string Id,
    string DisplayName,
    string FolderPath,
    IReadOnlyList<string> ReferenceImages,
    string? LoraPath,
    string? InstantIdPath,
    string? RigBlendPath,
    IReadOnlyList<string> Animations,
    string? DefaultVoiceProvider,
    string? DefaultVoiceId,
    string? PalettePath,
    string Hash);

public sealed record EnvironmentAsset(
    string Id,
    string DisplayName,
    string FolderPath,
    string? BlendTemplatePath,
    IReadOnlyList<string> Hdris,
    IReadOnlyList<string> MattePaintings,
    string Hash);

public sealed record AssetBibleSnapshot(
    int Version,
    DateTimeOffset UpdatedUtc,
    IReadOnlyList<CharacterAsset> Characters,
    IReadOnlyList<EnvironmentAsset> Environments);
