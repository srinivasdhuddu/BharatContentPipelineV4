using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using AssetFactoryService.Config;
using SharedLibrary.Models;
using AssetFactoryService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AssetFactoryService.Controllers;

/// <summary>
/// Handles scene image generation endpoints for the media pipeline.
/// Generates images for all scenes in a script with channel-specific variants.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/assets")]
public class SceneImageController : ControllerBase
{
    private readonly IImageGenerationService _imageGenerationService;

    public SceneImageController(IImageGenerationService imageGenerationService)
    {
        _imageGenerationService = imageGenerationService;
    }

    /// <summary>
    /// Generates scene images for all scenes in the provided script with character references.
    /// Creates 2 variants per scene (alternating camera angles/lighting) for YouTube-safe multi-channel distribution.
    /// </summary>
    /// <param name="request">The scene generation request containing script, character refs, and style settings.</param>
    /// <returns>List of generated scene image results with URLs and local file paths.</returns>
    [HttpPost("generate-scenes")]
    public async Task<ActionResult<List<SceneImageResult>>> GenerateScenes([FromBody] GenerateScenesRequest request)
    {
        if (request.Scenes == null || request.Scenes.Count == 0)
        {
            return BadRequest("Scenes list cannot be empty.");
        }

        var results = await _imageGenerationService.GenerateAllScenesAsync(
            request.Scenes,
            request.CharacterRefs ?? new Dictionary<string, CharacterReferenceResult>(),
            request.VisualArtStyle ?? string.Empty,
            request.Niche,
            request.ScriptId,
            request.VariantCount
        );

        return Ok(results);
    }

    /// <summary>
    /// Generates scene images for a single language channel variant.
    /// Uses ChannelVariantMap to determine which variant (1 or 2) based on language code.
    /// </summary>
    /// <param name="request">The scene generation request with language code for channel-specific variant.</param>
    /// <returns>List of generated scene image results for the specified channel variant.</returns>
    [HttpPost("generate-scenes-for-channel")]
    public async Task<ActionResult<List<SceneImageResult>>> GenerateScenesForChannel([FromBody] GenerateScenesForChannelRequest request)
    {
        if (request.Scenes == null || request.Scenes.Count == 0)
        {
            return BadRequest("Scenes list cannot be empty.");
        }

        // Get variant number based on language code
        var variantNumber = ChannelVariantMap.GetVariantForChannel(request.LanguageCode);

        try
        {
            var results = await _imageGenerationService.GenerateScenesForVariantAsync(
                request.Scenes,
                request.CharacterRefs ?? new Dictionary<string, CharacterReferenceResult>(),
                request.VisualArtStyle ?? string.Empty,
                request.Niche,
                request.ScriptId,
                variantNumber
            );

            return Ok(results);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(502, new { message = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(502, new { message = ex.Message });
        }
    }
}

/// <summary>
/// Request model for generating all scene images with variants.
/// </summary>
public class GenerateScenesRequest
{
    /// <summary>List of scenes from the script to generate images for.</summary>
    public List<SceneDescription> Scenes { get; set; } = [];

    /// <summary>Dictionary mapping character IDs to their reference image results.</summary>
    public Dictionary<string, CharacterReferenceResult>? CharacterRefs { get; set; }

    /// <summary>The locked visual art style from the script (e.g., "Traditional Indian painting style").</summary>
    public string? VisualArtStyle { get; set; }

    /// <summary>Content niche for style-specific image generation.</summary>
    public ContentNiche Niche { get; set; }

    /// <summary>Script identifier for organizing generated images.</summary>
    public Guid ScriptId { get; set; }

    /// <summary>Number of variants to generate per scene (default 2 for YouTube-safe distribution).</summary>
    public int VariantCount { get; set; } = 2;
}

/// <summary>
/// Request model for generating scene images for a specific language channel.
/// Uses ChannelVariantMap to determine the appropriate variant.
/// </summary>
public class GenerateScenesForChannelRequest
{
    /// <summary>List of scenes from the script to generate images for.</summary>
    public List<SceneDescription> Scenes { get; set; } = [];

    /// <summary>Dictionary mapping character IDs to their reference image results.</summary>
    public Dictionary<string, CharacterReferenceResult>? CharacterRefs { get; set; }

    /// <summary>The locked visual art style from the script.</summary>
    public string? VisualArtStyle { get; set; }

    /// <summary>Content niche for style-specific image generation.</summary>
    public ContentNiche Niche { get; set; }

    /// <summary>Script identifier for organizing generated images.</summary>
    public Guid ScriptId { get; set; }

    /// <summary>ISO 639-1 language code (e.g., "en", "hi", "te") to determine which variant to generate.</summary>
    public string LanguageCode { get; set; } = "en";
}
