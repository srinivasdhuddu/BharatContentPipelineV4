using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using SharedLibrary.Models;
using AssetFactoryService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AssetFactoryService.Controllers;

/// <summary>
/// Handles character portrait generation endpoints.
/// Generates canonical reference portraits for characters before scene image generation.
/// </summary>
[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/assets")]
public class CharacterImageController : ControllerBase
{
    private readonly ICharacterImageService _characterImageService;

    public CharacterImageController(ICharacterImageService characterImageService)
    {
        _characterImageService = characterImageService;
    }

    /// <summary>
    /// Generates a single character portrait from the character description.
    /// </summary>
    /// <param name="request">The character reference request with character details and style settings.</param>
    /// <returns>Character reference result with image URL and local file path.</returns>
    [HttpPost("generate-character")]
    public async Task<ActionResult<CharacterReferenceResult>> GenerateCharacterPortrait([FromBody] CharacterReferenceRequest request)
    {
        if (request.Character == null)
        {
            return BadRequest("Character information is required.");
        }

        try
        {
            var result = await _characterImageService.GenerateCharacterPortraitAsync(request);
            return Ok(result);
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

    /// <summary>
    /// Generates reference portraits for all characters in a script.
    /// </summary>
    /// <param name="request">The request containing all characters and style settings.</param>
    /// <returns>Dictionary mapping character IDs to their reference image results.</returns>
    [HttpPost("generate-all-characters")]
    public async Task<ActionResult<Dictionary<string, CharacterReferenceResult>>> GenerateAllCharacterPortraits(
        [FromBody] GenerateAllCharactersRequest request)
    {
        if (request.Characters == null || request.Characters.Count == 0)
        {
            return BadRequest("Characters list cannot be empty.");
        }

        var results = await _characterImageService.GenerateAllCharacterPortraitsAsync(
            request.Characters,
            request.VisualArtStyle ?? string.Empty,
            request.Niche,
            request.ScriptId
        );

        return Ok(results);
    }
}

/// <summary>
/// Request model for generating all character portraits in a script.
/// </summary>
public class GenerateAllCharactersRequest
{
    /// <summary>List of characters to generate portraits for.</summary>
    public List<Character> Characters { get; set; } = [];

    /// <summary>The locked visual art style from the script.</summary>
    public string? VisualArtStyle { get; set; }

    /// <summary>Content niche for style-specific generation.</summary>
    public ContentNiche Niche { get; set; }

    /// <summary>Script identifier for organizing generated images.</summary>
    public Guid ScriptId { get; set; }
}
