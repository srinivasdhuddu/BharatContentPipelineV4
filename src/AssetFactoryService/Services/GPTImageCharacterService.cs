using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;

namespace AssetFactoryService.Services;

/// <summary>
/// Generates character portrait reference images using OpenAI's GPT Image API.
/// These portraits are used as conditioning inputs to maintain character consistency
/// across all scene images.
/// </summary>
public class GPTImageCharacterService : ICharacterImageService
{
    private readonly HttpClient _httpClient;
    private readonly string _azureApiKey;
    private readonly string _imageGenerationEndpoint;
    private readonly string _mediaBasePath;
    private readonly ICostMeter? _meter;
    private const int DelayBetweenCharactersMs = 2000;

    public GPTImageCharacterService(
        HttpClient httpClient,
        string azureApiKey,
        string azureEndpoint,
        string deployment,
        string apiVersion,
        string mediaBasePath = "C:/BharatPipeline/media",
        ICostMeter? meter = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _azureApiKey = azureApiKey ?? throw new ArgumentNullException(nameof(azureApiKey));
        if (string.IsNullOrWhiteSpace(azureEndpoint)) throw new ArgumentNullException(nameof(azureEndpoint));
        if (string.IsNullOrWhiteSpace(deployment)) throw new ArgumentNullException(nameof(deployment));
        _mediaBasePath = mediaBasePath ?? throw new ArgumentNullException(nameof(mediaBasePath));
        _meter = meter;
        _imageGenerationEndpoint =
            $"{azureEndpoint.TrimEnd('/')}/openai/deployments/{deployment}/images/generations?api-version={apiVersion}";
    }

    /// <summary>
    /// Generates a single character portrait from the character description.
    /// </summary>
    public async Task<CharacterReferenceResult> GenerateCharacterPortraitAsync(CharacterReferenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Character);

        var prompt = BuildCharacterPrompt(request);

        var requestBody = new
        {
            model = "gpt-image-1",
            prompt = prompt,
            n = 1,
            size = "1024x1024",
            quality = "high"
        };

        var requestJson = JsonSerializer.Serialize(requestBody);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _imageGenerationEndpoint)
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json")
        };
        // Azure OpenAI uses the "api-key" header instead of Bearer auth.
        httpRequest.Headers.Add("api-key", _azureApiKey);

        var response = await _httpClient.SendAsync(httpRequest);
        var responseJson = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Azure OpenAI image API returned {(int)response.StatusCode} {response.ReasonPhrase}. Body: {responseJson}");
        }
        using var doc = JsonDocument.Parse(responseJson);
        var dataElement = doc.RootElement.GetProperty("data")[0];

        string? imageUrl = null;
        byte[] imageBytes;
        if (dataElement.TryGetProperty("url", out var urlElement))
        {
            imageUrl = urlElement.GetString();
            imageBytes = await _httpClient.GetByteArrayAsync(imageUrl);
        }
        else if (dataElement.TryGetProperty("b64_json", out var b64Element))
        {
            imageBytes = Convert.FromBase64String(b64Element.GetString() ?? string.Empty);
        }
        else
        {
            throw new InvalidOperationException("Azure OpenAI response did not contain image URL or base64 data");
        }

        // Save to local file system
        var localDir = Path.Combine(_mediaBasePath, request.ScriptId.ToString(), "characters");
        Directory.CreateDirectory(localDir);
        var localPath = Path.Combine(localDir, $"{request.Character.CharacterId}.png");
        await File.WriteAllBytesAsync(localPath, imageBytes);

        // COST.Bridge.Phase3 — emit AFTER durability boundary so meter failure cannot lose work.
        // Image generation is language-agnostic (asset reused across all languages); we book it
        // against Language.English as the bookkeeping convention. 1 call = 1 image.
        if (_meter is not null)
        {
            try
            {
                await _meter.RecordAsync(
                    eventId: Guid.NewGuid(),
                    jobId: request.ScriptId,
                    language: Language.English,
                    stage: PipelineStage.Video,
                    category: CostCategory.Video,
                    serviceName: "AssetFactoryService",
                    operation: "aoai.image.character",
                    units: 1,
                    unitType: CostUnits.Images);
            }
            catch (Exception costEx)
            {
                // COST.Bridge: meter.RecordAsync failed — best-effort, never break the producer flow.
                Console.Error.WriteLine($"COST.Bridge: meter.RecordAsync failed: {costEx.Message}");
            }
        }

        return new CharacterReferenceResult
        {
            CharacterId = request.Character.CharacterId,
            ReferenceImageUrl = imageUrl ?? string.Empty,
            LocalFilePath = localPath,
            ImageBytes = imageBytes
        };
    }

    /// <summary>
    /// Generates reference portraits for all characters in a script.
    /// </summary>
    public async Task<Dictionary<string, CharacterReferenceResult>> GenerateAllCharacterPortraitsAsync(
        List<Character> characters,
        string visualArtStyle,
        ContentNiche niche,
        Guid scriptId)
    {
        ArgumentNullException.ThrowIfNull(characters);

        var results = new Dictionary<string, CharacterReferenceResult>();

        for (int i = 0; i < characters.Count; i++)
        {
            var character = characters[i];
            var request = new CharacterReferenceRequest
            {
                Character = character,
                VisualArtStyle = visualArtStyle,
                Niche = niche,
                ScriptId = scriptId
            };

            var result = await GenerateCharacterPortraitAsync(request);
            results[character.CharacterId] = result;

            // Delay between character generations to avoid rate limiting
            // Skip delay after the last character
            if (i < characters.Count - 1)
            {
                await Task.Delay(DelayBetweenCharactersMs);
            }
        }

        return results;
    }

    /// <summary>
    /// Builds the character portrait prompt from the character description.
    /// </summary>
    private static string BuildCharacterPrompt(CharacterReferenceRequest request)
    {
        var character = request.Character;
        var promptParts = new List<string>
        {
            "Character portrait reference sheet",
            "Full body view, neutral pose, clean background, character design sheet quality"
        };

        if (!string.IsNullOrWhiteSpace(character.PhysicalDescription))
        {
            promptParts.Insert(1, character.PhysicalDescription);
        }

        if (!string.IsNullOrWhiteSpace(character.Clothing))
        {
            promptParts.Insert(2, $"Wearing: {character.Clothing}");
        }

        if (!string.IsNullOrWhiteSpace(character.DistinctiveFeatures))
        {
            promptParts.Insert(3, $"Distinctive features: {character.DistinctiveFeatures}");
        }

        // Add niche-specific style
        var nicheStyle = GetNicheStyle(request.Niche);
        promptParts.Add($"Style: {nicheStyle}");

        // Add the locked visual art style
        if (!string.IsNullOrWhiteSpace(request.VisualArtStyle))
        {
            promptParts.Add($"Art style: {request.VisualArtStyle}");
        }

        // Add character-specific art notes if present
        if (!string.IsNullOrWhiteSpace(character.ArtStyleNotes))
        {
            promptParts.Add(character.ArtStyleNotes);
        }

        return string.Join(". ", promptParts) + ".";
    }

    /// <summary>
    /// Returns style hints appropriate for the content niche.
    /// </summary>
    private static string GetNicheStyle(ContentNiche niche)
    {
        return niche switch
        {
            ContentNiche.HinduPhilosophy => "traditional Indian temple art, warm divine golden light, sacred iconography",
            ContentNiche.Vedas => "ancient sacred manuscript aesthetic, ritual fire warmth, vedic symbolism",
            ContentNiche.IndianHistory => "historical portrait painting, regal composition, architectural backdrop",
            ContentNiche.MoralStories => "colorful storybook illustration, warm friendly expressions, Indian folk art",
            ContentNiche.TechForBharat => "modern clean design, professional appearance, saffron blue tones",
            _ => "rich detailed Indian visual style"
        };
    }
}
