using SharedLibrary.Models;

namespace ContentService.Services;

/// <summary>
/// Application-layer service for content generation.
/// Owns request validation, structured logging, and result enrichment.
/// Delegates all script generation to <see cref="IScriptGenerationService"/> (OpenAI).
/// </summary>
public class ContentGenerationService : IContentGenerationService
{
    // private readonly ScriptService.Services.IScriptGenerationService _openAiScriptService; // Removed for microservice decoupling
    private readonly ILogger<ContentGenerationService> _logger;
    private readonly IHttpClientFactory _httpClientFactory;

    public ContentGenerationService(ILogger<ContentGenerationService> logger, IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<GeneratedScript> GenerateAsync(ScriptRequest request, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Content generation started. Topic={Topic} Niche={Niche} Duration={Duration}min Language={Lang}",
            request.Topic, request.Niche, request.TargetDurationMinutes, request.PrimaryLanguage);

        ct.ThrowIfCancellationRequested();

        // Map ScriptRequest to CreateJobRequest
        var openAiRequest = new SharedLibrary.DTOs.CreateJobRequest
        {
            Topic = request.Topic,
            Niche = (SharedLibrary.Enums.Niche)(int)request.Niche, // assumes enums are compatible
            ToneStyle = request.ToneStyle,
            DurationMinutes = request.TargetDurationMinutes
        };

        var jobId = Guid.NewGuid();

    // Call ScriptService via HTTP
    var client = _httpClientFactory.CreateClient("ScriptService");
    var response = await client.PostAsJsonAsync("/api/script/generate", openAiRequest, ct);
    response.EnsureSuccessStatusCode();
    var script = await response.Content.ReadFromJsonAsync<SharedLibrary.Models.Script>(cancellationToken: ct);


        // Map Script (OpenAI) to GeneratedScript (pipeline)

        var generatedScript = new GeneratedScript
        {
            ScriptId = script.Id,
            Title = script.Title,
            Description = script.Description,
            Tags = script.Tags ?? new List<string>(),
            ThumbnailText = script.ThumbnailText,
            SEOKeywords = script.SEOKeywords ?? new List<string>(),
            DurationEstimate = script.DurationEstimate,
            NarrationText = script.NarrationText,
            // TODO: Map Scenes, Characters, etc. if needed
        };

        _logger.LogInformation(
            "Content generation complete. ScriptId={ScriptId} Title={Title}",
            generatedScript.ScriptId, generatedScript.Title);

        return generatedScript;
    }
}
