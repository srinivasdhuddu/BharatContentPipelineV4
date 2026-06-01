using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using AssetFactoryService.Services;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Enums;

namespace AssetFactoryService.Controllers;

/// <summary>
/// Generates per-channel YouTube thumbnails. Moved here from MediaService in CL.5
/// because thumbnails are image assets — AssetFactoryService is the canonical
/// image-asset producer (see CL.3). Five layout templates × 11 languages × niche
/// colour palette → unique thumbnail per channel for YouTube duplicate-avoidance.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/assets")]
public class ThumbnailController : ControllerBase
{
    private readonly IThumbnailService _thumbnailService;
    private readonly ILogger<ThumbnailController> _logger;

    public ThumbnailController(IThumbnailService thumbnailService, ILogger<ThumbnailController> logger)
    {
        _thumbnailService = thumbnailService;
        _logger = logger;
    }

    /// <summary>
    /// Generates unique thumbnails for all language channels.
    /// Each channel gets a different layout + translated title + niche colours.
    /// </summary>
    /// <param name="request">Request containing script id, titles per language, niche, optional background image.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Dictionary mapping language code to generated thumbnail path.</returns>
    [HttpPost("generate-all-thumbnails")]
    [ProducesResponseType(typeof(GenerateAllThumbnailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GenerateAllThumbnailsResponse>> GenerateAllThumbnails(
        [FromBody] GenerateAllThumbnailsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.ScriptId == Guid.Empty)
        {
            return BadRequest("ScriptId is required.");
        }

        if (request.Titles == null || request.Titles.Count == 0)
        {
            return BadRequest("Titles dictionary is required and cannot be empty.");
        }

        _logger.LogInformation(
            "Generating thumbnails for {Count} languages, script {ScriptId}",
            request.Titles.Count, request.ScriptId);

        try
        {
            var results = await _thumbnailService.GenerateAllThumbnailsAsync(
                request.ScriptId,
                request.Titles,
                request.Niche,
                request.BackgroundImagePath,
                cancellationToken);

            var response = new GenerateAllThumbnailsResponse
            {
                ScriptId = request.ScriptId,
                ThumbnailPaths = results.ToDictionary(
                    kvp => kvp.Key.ToString().ToLowerInvariant(),
                    kvp => kvp.Value),
                GeneratedCount = results.Count,
                CompletedAt = DateTime.UtcNow
            };

            _logger.LogInformation(
                "Generated {Count} thumbnails for script {ScriptId}",
                results.Count, request.ScriptId);

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating thumbnails for script {ScriptId}", request.ScriptId);
            return StatusCode(500, $"Internal server error: {ex.Message}");
        }
    }
}

/// <summary>Request model for generating thumbnails for all channels.</summary>
public class GenerateAllThumbnailsRequest
{
    /// <summary>Script identifier for file organization.</summary>
    public Guid ScriptId { get; set; }

    /// <summary>Dictionary mapping Language enum to translated title.</summary>
    public Dictionary<Language, string> Titles { get; set; } = new();

    /// <summary>Content niche for color palette selection.</summary>
    public Niche Niche { get; set; }

    /// <summary>Optional path to background scene image.</summary>
    public string? BackgroundImagePath { get; set; }
}

/// <summary>Response model for thumbnail generation.</summary>
public class GenerateAllThumbnailsResponse
{
    /// <summary>Script ID thumbnails were generated for.</summary>
    public Guid ScriptId { get; set; }

    /// <summary>Dictionary mapping language code to thumbnail file path.</summary>
    public Dictionary<string, string> ThumbnailPaths { get; set; } = new();

    /// <summary>Number of thumbnails successfully generated.</summary>
    public int GeneratedCount { get; set; }

    /// <summary>Timestamp when generation completed.</summary>
    public DateTime CompletedAt { get; set; }
}
