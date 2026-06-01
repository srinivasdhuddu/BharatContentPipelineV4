using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LabService.Models;

/// <summary>
/// Kinds of assets the Lab can surface. Maps 1:1 to asset-library filter chips
/// on the UI. Keep numerical values stable — they're persisted in
/// <see cref="AssetMetadataEntity.AssetKind"/>.
/// </summary>
public enum LabAssetKind
{
    Unknown        = 0,
    SceneImage     = 1,
    CharacterImage = 2,
    BackgroundMusic = 3,
    VoiceAudio     = 4,
    CinematicVideo = 5,
    ThumbnailImage = 6
}

// ═══════════════════════════════════════════════════════════════════════════════
// PERSISTED (EF) — owned by LabService, lab schema
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Per-asset creator-curation metadata (tags, favorite flag, usage counter).
/// The file itself lives on the shared <c>bharat_media</c> volume; this row is
/// keyed by the stable relative path inside that volume (e.g. <c>render/abc.mp4</c>).
/// </summary>
[Table("AssetMetadata", Schema = "lab")]
public class AssetMetadataEntity
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Relative path inside the shared media root (no leading slash).</summary>
    [MaxLength(512)]
    public string RelativePath { get; set; } = string.Empty;

    public LabAssetKind AssetKind { get; set; }

    [MaxLength(256)]
    public string? DisplayName { get; set; }

    /// <summary>Comma-separated lowercase tags for quick LIKE search.</summary>
    [MaxLength(1024)]
    public string? Tags { get; set; }

    public bool IsFavorite { get; set; }

    public int ReuseCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Optional back-reference to the job/language that produced this asset.</summary>
    public Guid? JobId { get; set; }

    [MaxLength(16)]
    public string? Language { get; set; }
}

/// <summary>
/// Per-scene edit history — records every mutation made inside the Video Edit Lab.
/// Append-only; the current state is always the MAX(Version) row.
/// </summary>
[Table("SceneEdits", Schema = "lab")]
public class SceneEditEntity
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid JobId { get; set; }

    [MaxLength(16)]
    public string Language { get; set; } = string.Empty;

    public int SceneNumber { get; set; }

    public int Version { get; set; } = 1;

    public string? NarrationText { get; set; }

    [MaxLength(512)]
    public string? ImageRelativePath { get; set; }

    [MaxLength(512)]
    public string? BgmRelativePath { get; set; }

    public double? StartMs { get; set; }
    public double? DurationMs { get; set; }

    /// <summary>Free-form JSON for future camera/parallax tweaks.</summary>
    public string? ParamsJson { get; set; }

    /// <summary>True once this scene has been re-rendered through CinematicRenderService.</summary>
    public bool IsApplied { get; set; }

    [MaxLength(64)]
    public string? EditedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ═══════════════════════════════════════════════════════════════════════════════
// DTOs (API surface)
// ═══════════════════════════════════════════════════════════════════════════════

public record AssetRow(
    Guid     Id,
    LabAssetKind Kind,
    string   RelativePath,
    string   Url,
    string   DisplayName,
    long     FileSizeBytes,
    DateTime ModifiedUtc,
    bool     IsFavorite,
    int      ReuseCount,
    string[] Tags,
    Guid?    JobId,
    string?  Language
);

public record AssetListResponse(
    int       Total,
    int       Page,
    int       PageSize,
    AssetRow[] Items,
    Dictionary<string,int> CountsByKind
);

public record AssetStats(
    int SceneImages,
    int CharacterImages,
    int BackgroundMusic,
    int VoiceAudio,
    int CinematicVideos,
    int Favorites,
    long TotalBytes
);

public record ToggleFavoriteRequest(bool IsFavorite);
public record AddTagsRequest(string[] Tags);

/// <summary>
/// Request a brand-new asset from a free-text prompt. Kind = "SceneImage" | "CharacterImage".
/// </summary>
public class GenerateAssetRequest
{
    public string Kind     { get; set; } = "SceneImage";
    public string Prompt   { get; set; } = string.Empty;
    public string? ArtStyle { get; set; }
    public int Niche       { get; set; } = 0;
}

public class GenerateAssetResponse
{
    public bool Success         { get; set; }
    public string? RelativePath { get; set; }
    public LabAssetKind? AssetKind { get; set; }
    public string? Message      { get; set; }
}

public record SceneDto(
    int      SceneNumber,
    string   NarrationSegment,
    string?  ImageUrl,
    string?  ImageRelativePath,
    double?  StartMs,
    double?  DurationMs,
    bool     HasEdits,
    int      Version
);

public record SceneListResponse(
    Guid   JobId,
    string Language,
    double? TotalDurationSec,
    SceneDto[] Scenes
);

public record UpdateSceneRequest(
    string? NarrationText,
    string? ImageRelativePath,
    string? BgmRelativePath,
    double? StartMs,
    double? DurationMs,
    string? ParamsJson,
    string? EditedBy
);

public record RegenerateSceneImageRequest(
    string? VisualDescription,
    string? VisualArtStyle,
    string? EditedBy
);

public record ReRenderResponse(
    Guid   JobId,
    string Language,
    Guid   RenderId,
    string Status,
    string Message
);
