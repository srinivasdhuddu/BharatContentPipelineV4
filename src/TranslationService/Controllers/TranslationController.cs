using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Models;
using TranslationService.Services;

namespace TranslationService.Controllers;

[Authorize(Roles = BharatRoles.EditorOrAbove)]
[ApiController]
[Route("api/[controller]")]
public class TranslationController : ControllerBase
{
    private readonly ITranslationService _service;
    private readonly AzureTranslationService _azureService;
    private readonly ILogger<TranslationController> _logger;

    public TranslationController(
        ITranslationService service,
        AzureTranslationService azureService,
        ILogger<TranslationController> logger)
    {
        _service = service;
        _azureService = azureService;
        _logger = logger;
    }

    /// <summary>
    /// Translates a script to all 10 Indian languages using Azure Translation.
    /// Uses Redis caching with key "trans:{src}:{tgt}:{MD5}" and 24hr TTL.
    /// </summary>
    [HttpPost("translate-script")]
    [ProducesResponseType(typeof(ApiResponse<BulkTranslationResult>), 200)]
    public async Task<IActionResult> TranslateScript([FromBody] Script script, CancellationToken ct)
    {
        try
        {
            // Sanitize user input for logging to prevent log forging
            var safeTitle = script.Title?.Replace("\n", " ").Replace("\r", " ") ?? "(null)";
            _logger.LogInformation(
                "TranslateScript request for '{Title}' (JobId: {JobId})",
                safeTitle, script.JobId);

            var result = await _azureService.TranslateScriptToAllLanguagesAsync(script, ct);

            return Ok(ApiResponse<BulkTranslationResult>.Ok(result));
        }
        catch (Exception ex)
        {
            var safeTitle = script.Title?.Replace("\n", " ").Replace("\r", " ") ?? "(null)";
            _logger.LogError(ex, "TranslateScript failed for '{Title}'", safeTitle);
            return StatusCode(500, ApiResponse<BulkTranslationResult>.Fail(ex.Message));
        }
    }

    /// <summary>Translate a script into all 11 languages.</summary>
    [HttpPost("translate-all")]
    [ProducesResponseType(typeof(ApiResponse<List<LanguageVariant>>), 200)]
    public async Task<IActionResult> TranslateAll([FromBody] Script script, CancellationToken ct)
    {
        try
        {
            var variants = await _service.TranslateAllAsync(script, ct);
            return Ok(ApiResponse<List<LanguageVariant>>.Ok(variants));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "TranslateAll failed");
            return StatusCode(500, ApiResponse<List<LanguageVariant>>.Fail(ex.Message));
        }
    }

    /// <summary>Translate a script into a single language.</summary>
    [HttpPost("translate/{language}")]
    [ProducesResponseType(typeof(ApiResponse<LanguageVariant>), 200)]
    public async Task<IActionResult> Translate([FromRoute] Language language,
        [FromBody] Script script, CancellationToken ct)
    {
        try
        {
            var variant = await _service.TranslateAsync(script, language, ct);
            return Ok(ApiResponse<LanguageVariant>.Ok(variant));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Translate failed for {Language}", language);
            return StatusCode(500, ApiResponse<LanguageVariant>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Localize content for a specific language.
    /// This is used by the orchestrator's TranslationStageExecutor.
    /// </summary>
    [HttpPost("localize")]
    [ProducesResponseType(typeof(ApiResponse<LocalizationResult>), 200)]
    public async Task<IActionResult> Localize(CancellationToken ct)
    {
        try
        {
            // Read raw body for debugging
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync();
            _logger.LogInformation("Localize raw body: {Body}", rawBody);

            if (string.IsNullOrWhiteSpace(rawBody))
            {
                return BadRequest(ApiResponse<LocalizationResult>.Fail("Request body is empty"));
            }

            var request = System.Text.Json.JsonSerializer.Deserialize<LocalizationRequest>(rawBody, 
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            
            if (request == null)
            {
                return BadRequest(ApiResponse<LocalizationResult>.Fail("Failed to deserialize request body"));
            }

            _logger.LogInformation("Localize request for language {Language}", request.TargetLanguage);

            // Parse the target language
            if (!Enum.TryParse<Language>(request.TargetLanguage, out var targetLanguage))
            {
                return BadRequest(ApiResponse<LocalizationResult>.Fail($"Invalid target language: {request.TargetLanguage}"));
            }

            // Create a Script object from the request
            // Tags is stored as comma-separated string, split it for Script
            var tagsList = string.IsNullOrWhiteSpace(request.Tags) 
                ? new List<string>() 
                : request.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            
            var script = new Script
            {
                Title = request.Title ?? string.Empty,
                Description = request.Description ?? string.Empty,
                NarrationText = request.NarrationText ?? string.Empty,
                Tags = tagsList,
                ThumbnailText = request.ThumbnailText ?? string.Empty
            };

            // Translate to the target language
            var variant = await _service.TranslateAsync(script, targetLanguage, ct);

            // Convert to LocalizationResult
            var result = new LocalizationResult
            {
                TranslatedTitle = variant.TranslatedTitle ?? script.Title,
                TranslatedDescription = variant.TranslatedDescription ?? script.Description,
                TranslatedNarration = variant.TranslatedNarration ?? script.NarrationText,
                TranslatedTags = variant.TranslatedTags ?? script.Tags,
                TranslatedThumbnailText = request.ThumbnailText ?? string.Empty,  // TODO: Add thumbnail translation
                Language = targetLanguage.ToString(),
                LanguageCode = request.TargetLanguageCode ?? SharedLibrary.Constants.LanguageConstants.GetCode(targetLanguage),
                CharactersProcessed = (variant.TranslatedNarration?.Length ?? 0) + 
                                      (variant.TranslatedTitle?.Length ?? 0) + 
                                      (variant.TranslatedDescription?.Length ?? 0),
                TranslationCostUsd = 0.001m  // Estimate
            };

            return Ok(ApiResponse<LocalizationResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Localize failed");
            return StatusCode(500, ApiResponse<LocalizationResult>.Fail(ex.Message));
        }
    }
}
