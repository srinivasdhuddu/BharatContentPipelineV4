using LabService.Data;
using LabService.Models;
using Microsoft.EntityFrameworkCore;

namespace LabService.Services;

/// <summary>
/// Walks the shared media volume, unions filesystem entries with lab DB metadata,
/// and returns paginated, filterable asset rows. The volume is treated as the
/// source-of-truth — DB rows are augmentation only.
/// </summary>
public interface IAssetScanner
{
    Task<AssetListResponse> ListAsync(
        LabAssetKind? kind, string? query, bool? favoritesOnly,
        int page, int pageSize, CancellationToken ct);

    Task<AssetStats> GetStatsAsync(CancellationToken ct);

    Task<AssetMetadataEntity> UpsertAsync(
        string relativePath, LabAssetKind kind,
        Action<AssetMetadataEntity> mutate, CancellationToken ct);
}

public class FileSystemAssetScanner : IAssetScanner
{
    private readonly LabDbContext _db;
    private readonly string _root;
    private readonly ILogger<FileSystemAssetScanner> _logger;

    // Subfolder → (AssetKind, accepted-extensions)
    private static readonly (string Folder, LabAssetKind Kind, string[] Exts)[] ScanMap = new[]
    {
        ("render",     LabAssetKind.CinematicVideo,  new[] { ".mp4", ".mov", ".webm" }),
        ("video",      LabAssetKind.CinematicVideo,  new[] { ".mp4", ".mov", ".webm" }),
        ("scenes",     LabAssetKind.SceneImage,      new[] { ".png", ".jpg", ".jpeg", ".webp" }),
        ("characters", LabAssetKind.CharacterImage,  new[] { ".png", ".jpg", ".jpeg", ".webp" }),
        ("thumbnails", LabAssetKind.ThumbnailImage,  new[] { ".png", ".jpg", ".jpeg", ".webp" }),
        ("bgm",        LabAssetKind.BackgroundMusic, new[] { ".mp3", ".wav", ".m4a", ".ogg" }),
        ("audio",      LabAssetKind.VoiceAudio,      new[] { ".mp3", ".wav", ".m4a", ".ogg" })
    };

    public FileSystemAssetScanner(LabDbContext db, IConfiguration cfg, ILogger<FileSystemAssetScanner> logger)
    {
        _db = db;
        _root = cfg["MediaStorage:BasePath"] ?? "/app/media";
        _logger = logger;
    }

    public async Task<AssetListResponse> ListAsync(
        LabAssetKind? kind, string? query, bool? favoritesOnly,
        int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var all = ScanAll();
        var meta = await _db.AssetMetadata.ToDictionaryAsync(m => m.RelativePath, ct);

        var merged = all.Select(f =>
        {
            meta.TryGetValue(f.RelativePath, out var m);
            var tags = string.IsNullOrWhiteSpace(m?.Tags)
                ? Array.Empty<string>()
                : m!.Tags!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return new AssetRow(
                Id:            m?.Id ?? Guid.Empty,
                Kind:          f.Kind,
                RelativePath:  f.RelativePath,
                Url:           BuildUrl(f.Kind, f.RelativePath),
                DisplayName:   m?.DisplayName ?? Path.GetFileName(f.RelativePath),
                FileSizeBytes: f.FileSize,
                ModifiedUtc:   f.Modified,
                IsFavorite:    m?.IsFavorite ?? false,
                ReuseCount:    m?.ReuseCount ?? 0,
                Tags:          tags,
                JobId:         m?.JobId,
                Language:      m?.Language
            );
        }).ToList();

        var counts = merged.GroupBy(r => r.Kind.ToString())
                           .ToDictionary(g => g.Key, g => g.Count());

        // filters
        IEnumerable<AssetRow> q = merged;
        if (kind.HasValue)            q = q.Where(r => r.Kind == kind.Value);
        if (favoritesOnly == true)    q = q.Where(r => r.IsFavorite);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim().ToLowerInvariant();
            q = q.Where(r =>
                r.DisplayName.ToLowerInvariant().Contains(needle) ||
                r.RelativePath.ToLowerInvariant().Contains(needle) ||
                (r.Tags != null && r.Tags.Any(t => t.ToLowerInvariant().Contains(needle))));
        }

        // newest first
        var ordered = q.OrderByDescending(r => r.ModifiedUtc).ToList();
        var total = ordered.Count;
        var slice = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray();

        return new AssetListResponse(total, page, pageSize, slice, counts);
    }

    public async Task<AssetStats> GetStatsAsync(CancellationToken ct)
    {
        var files = ScanAll();
        var byKind = files.GroupBy(f => f.Kind).ToDictionary(g => g.Key, g => g.Count());
        var bytes  = files.Sum(f => f.FileSize);
        var favs   = await _db.AssetMetadata.CountAsync(x => x.IsFavorite, ct);

        return new AssetStats(
            SceneImages:     byKind.GetValueOrDefault(LabAssetKind.SceneImage),
            CharacterImages: byKind.GetValueOrDefault(LabAssetKind.CharacterImage),
            BackgroundMusic: byKind.GetValueOrDefault(LabAssetKind.BackgroundMusic),
            VoiceAudio:      byKind.GetValueOrDefault(LabAssetKind.VoiceAudio),
            CinematicVideos: byKind.GetValueOrDefault(LabAssetKind.CinematicVideo),
            Favorites:       favs,
            TotalBytes:      bytes
        );
    }

    public async Task<AssetMetadataEntity> UpsertAsync(
        string relativePath, LabAssetKind kind,
        Action<AssetMetadataEntity> mutate, CancellationToken ct)
    {
        var row = await _db.AssetMetadata.FirstOrDefaultAsync(x => x.RelativePath == relativePath, ct);
        if (row == null)
        {
            row = new AssetMetadataEntity
            {
                RelativePath = relativePath,
                AssetKind    = kind,
                DisplayName  = Path.GetFileName(relativePath)
            };
            _db.AssetMetadata.Add(row);
        }
        mutate(row);
        row.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return row;
    }

    // ─── internals ───────────────────────────────────────────────────────────

    private record ScanHit(string RelativePath, LabAssetKind Kind, long FileSize, DateTime Modified);

    private List<ScanHit> ScanAll()
    {
        var hits = new List<ScanHit>();
        if (!Directory.Exists(_root))
        {
            _logger.LogWarning("MediaStorage root does not exist: {Root}", _root);
            return hits;
        }

        // Build a lookup: folder-name → (kind, allowed-extensions)
        var folderLookup = ScanMap.ToDictionary(
            m => m.Folder,
            m => (m.Kind, m.Exts),
            StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                var rel = Path.GetRelativePath(_root, file).Replace('\\', '/');

                // Find the FIRST matching folder-name anywhere in the path segments.
                // This supports both flat (/characters/x.png) and nested (/jobId/characters/x.png) layouts.
                var segments = rel.Split('/');
                LabAssetKind? matchedKind = null;
                foreach (var seg in segments[..^1]) // exclude filename
                {
                    if (folderLookup.TryGetValue(seg, out var entry) && entry.Exts.Contains(ext))
                    {
                        matchedKind = entry.Kind;
                        break;
                    }
                }

                if (matchedKind is null) continue;

                var fi = new FileInfo(file);
                hits.Add(new ScanHit(rel, matchedKind.Value, fi.Length, fi.LastWriteTimeUtc));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to scan {Root}", _root);
        }
        return hits;
    }

    private static string BuildUrl(LabAssetKind kind, string relativePath)
    {
        // Flat layouts: /render/x.mp4, /scenes/x.png, /characters/x.png, /audio/x.mp3
        //   → dedicated endpoints (existing).
        // Nested layouts: /{scriptId}/characters/x.png, /{scriptId}/scenes/..., etc.
        //   → catch-all /api/media/file/{**relativePath}
        var firstSlash = relativePath.IndexOf('/');
        if (firstSlash <= 0) return $"/api/media/file/{relativePath}";

        var folder = relativePath[..firstSlash];
        var rest = relativePath[(firstSlash + 1)..];

        // Only use the dedicated flat endpoints if the subfolder is top-level AND
        // there are no further subfolders (rest has no '/').
        if (!rest.Contains('/'))
        {
            return folder switch
            {
                "render"     => $"/api/media/render/{rest}",
                "scenes"     => $"/api/media/scenes/{rest}",
                "characters" => $"/api/media/characters/{rest}",
                "audio"      => $"/api/media/audio/{rest}",
                _            => $"/api/media/file/{relativePath}"
            };
        }

        // Nested — fall back to catch-all.
        return $"/api/media/file/{relativePath}";
    }
}
