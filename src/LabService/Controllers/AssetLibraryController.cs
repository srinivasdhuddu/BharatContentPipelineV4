using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using LabService.Models;
using LabService.Services;
using Microsoft.AspNetCore.Mvc;

namespace LabService.Controllers;

/// <summary>
/// M2 — Asset Library Lab. Unified, filterable, reusable view of every creative
/// artifact the pipeline has produced: scene images, character refs, BGM, voice
/// audio, cinematic videos. Backed by a filesystem scan of the shared media
/// volume with DB-augmented curation metadata (favorites, tags, reuse count).
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/lab/assets")]
public class AssetLibraryController : ControllerBase
{
    private readonly IAssetScanner _scanner;
    private readonly ILabHttpDispatcher _dispatcher;
    private readonly ILogger<AssetLibraryController> _logger;

    public AssetLibraryController(IAssetScanner scanner, ILabHttpDispatcher dispatcher, ILogger<AssetLibraryController> logger)
    {
        _scanner = scanner;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    /// <summary>List assets with filters. Everything optional; all default to "no filter".</summary>
    [HttpGet]
    public async Task<ActionResult<AssetListResponse>> List(
        [FromQuery] LabAssetKind? kind,
        [FromQuery] string? q,
        [FromQuery] bool? favoritesOnly,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 60,
        CancellationToken ct = default)
    {
        var result = await _scanner.ListAsync(kind, q, favoritesOnly, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>Aggregate counts + total storage used — powers the dashboard header chips.</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<AssetStats>> Stats(CancellationToken ct)
        => Ok(await _scanner.GetStatsAsync(ct));

    /// <summary>Toggle the favorite flag on a single asset (by relative path).</summary>
    [HttpPost("favorite")]
    public async Task<ActionResult<AssetMetadataEntity>> ToggleFavorite(
        [FromQuery] string relativePath,
        [FromQuery] LabAssetKind kind,
        [FromBody]  ToggleFavoriteRequest body,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return BadRequest("relativePath required.");
        var row = await _scanner.UpsertAsync(relativePath, kind, r => r.IsFavorite = body.IsFavorite, ct);
        return Ok(row);
    }

    /// <summary>Replace the tag set on an asset (tags stored as comma-separated lowercase).</summary>
    [HttpPost("tags")]
    public async Task<ActionResult<AssetMetadataEntity>> SetTags(
        [FromQuery] string relativePath,
        [FromQuery] LabAssetKind kind,
        [FromBody]  AddTagsRequest body,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return BadRequest("relativePath required.");
        var tags = string.Join(",", (body.Tags ?? Array.Empty<string>())
            .Select(t => t?.Trim().ToLowerInvariant())
            .Where(t => !string.IsNullOrWhiteSpace(t)));
        var row = await _scanner.UpsertAsync(relativePath, kind, r => r.Tags = tags, ct);
        return Ok(row);
    }

    /// <summary>Bump reuse counter when the user drags an asset into a new job/scene.</summary>
    [HttpPost("reuse")]
    public async Task<ActionResult<AssetMetadataEntity>> BumpReuse(
        [FromQuery] string relativePath,
        [FromQuery] LabAssetKind kind,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return BadRequest("relativePath required.");
        var row = await _scanner.UpsertAsync(relativePath, kind, r => r.ReuseCount++, ct);
        return Ok(row);
    }

    /// <summary>
    /// Generate a brand-new asset from a free-text prompt. Delegates to AssetFactoryService
    /// (GPT-Image under the hood). Kind = "SceneImage" | "CharacterImage".
    /// On success, registers the asset in lab.AssetMetadata so it immediately appears
    /// in the library, and returns the new AssetRow.
    /// </summary>
    [HttpPost("generate")]
    public async Task<ActionResult<GenerateAssetResponse>> Generate(
        [FromBody] GenerateAssetRequest req,
        CancellationToken ct)
    {
        if (req is null || string.IsNullOrWhiteSpace(req.Prompt))
            return BadRequest("Prompt is required.");
        var kind = string.Equals(req.Kind, "CharacterImage", StringComparison.OrdinalIgnoreCase)
            ? LabAssetKind.CharacterImage
            : LabAssetKind.SceneImage;

        _logger.LogInformation("Lab generate-asset: kind={Kind} promptLen={Len}", kind, req.Prompt.Length);

        var (localPath, error) = await _dispatcher.GenerateStandaloneAssetDetailedAsync(
            kind.ToString(), req.Prompt, req.ArtStyle, req.Niche, ct);

        if (string.IsNullOrWhiteSpace(localPath))
            return StatusCode(502, new GenerateAssetResponse
            {
                Success = false,
                Message = error ?? "AssetFactoryService did not return a file. Check labservice + assetfactoryservice logs."
            });

        // Convert absolute /app/media/... to relative (same logic the scanner uses).
        var rel = localPath.Replace('\\', '/');
        var idx = rel.IndexOf("/app/media/", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) rel = rel.Substring(idx + "/app/media/".Length);
        rel = rel.TrimStart('/');

        // Persist metadata so tags/favorites can be attached immediately.
        var row = await _scanner.UpsertAsync(rel, kind, r =>
        {
            if (string.IsNullOrWhiteSpace(r.DisplayName))
                r.DisplayName = req.Prompt.Length > 80 ? req.Prompt.Substring(0, 80) + "…" : req.Prompt;
        }, ct);

        return Ok(new GenerateAssetResponse
        {
            Success      = true,
            RelativePath = rel,
            AssetKind    = kind,
            Message      = "Generated."
        });
    }
}
