using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;

namespace ScriptService.Services;

public class OpenAIScriptService : IScriptGenerationService
{
    private const string ClientName = "OpenAI";
    // Reuse ClaudeScriptService.NarrationSep if needed
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly JsonSerializerOptions InOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _http;
    private readonly IConfiguration _config;
    private readonly ILogger<OpenAIScriptService> _logger;
    private readonly ICostMeter? _meter;

    public OpenAIScriptService(IHttpClientFactory http, IConfiguration config, ILogger<OpenAIScriptService> logger, ICostMeter? meter = null)
    {
        _http = http;
        _config = config;
        _logger = logger;
        _meter = meter;
    }

    public async Task<Script> GenerateAsync(CreateJobRequest request, Guid jobId, CancellationToken ct = default)
    {
        // Azure OpenAI configuration (switched from public OpenAI 2026-04-24)
        var apiKey = _config["AzureOpenAI:ApiKey"]
                     ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY")
                     ?? throw new InvalidOperationException("AzureOpenAI:ApiKey / AZURE_OPENAI_API_KEY not set");
        var endpoint = (_config["AzureOpenAI:Endpoint"]
                        ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")
                        ?? throw new InvalidOperationException("AzureOpenAI:Endpoint / AZURE_OPENAI_ENDPOINT not set"))
                       .TrimEnd('/');
        var deployment = _config["AzureOpenAI:ChatDeployment"]
                         ?? _config["AzureOpenAI:Deployment"]
                         ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_CHAT_DEPLOYMENT")
                         ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT")
                         ?? throw new InvalidOperationException("AzureOpenAI:Deployment / AZURE_OPENAI_DEPLOYMENT not set");
        var apiVersion = _config["AzureOpenAI:ApiVersion"]
                         ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_API_VERSION")
                         ?? "2024-10-21";
        var model = _config["OpenAI:Model"] ?? deployment; // deployment name is authoritative on Azure; kept for logs/body
        var url = $"{endpoint}/openai/deployments/{deployment}/chat/completions?api-version={apiVersion}";

        // Claude and OpenAI both cap response length via max_tokens.
        // For long-form Indic narration (≈3-4 tokens per word in UTF-8), the default cap
        // truncates multi-minute scripts to ~300 words. Scale with duration.
        var baseMaxTokens  = int.Parse(_config["AzureOpenAI:MaxTokens"] ?? _config["OpenAI:MaxTokens"]   ?? "4096");
        var tokensPerMin   = int.Parse(_config["AzureOpenAI:TokensPerMin"] ?? _config["OpenAI:TokensPerMin"] ?? "900");
        var duration       = request.DurationMinutes > 0 ? request.DurationMinutes : 6;
        var langMultiplier = request.PrimaryLanguage == SharedLibrary.Enums.Language.English ? 1.0 : 1.4;
        // gpt-4o / gpt-4o-mini cap output at 16384 tokens per request.
        var maxTokens      = Math.Min(16384, Math.Max(baseMaxTokens, (int)Math.Ceiling(duration * tokensPerMin * langMultiplier)));

        _logger.LogInformation(
            "Generating script with Azure OpenAI. Topic={Topic} Niche={Niche} Deployment={Deployment} Language={Lang} Duration={Min}m MaxTokens={Tokens}",
            request.Topic, request.Niche, deployment, request.PrimaryLanguage, duration, maxTokens);

        var systemPrompt = ClaudeScriptService.BuildSystemPrompt(request);
        var userPrompt = ClaudeScriptService.BuildUserPrompt(request);

        // Newer Azure OpenAI deployments (o-series, gpt-5, gpt-4.1+) reject `max_tokens`
        // and require `max_completion_tokens`. Older gpt-4o deployments accept both.
        // Default to the new param; allow override via config for legacy endpoints.
        var tokenParam = _config["AzureOpenAI:TokenParam"]
                         ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_TOKEN_PARAM")
                         ?? "max_completion_tokens";

        var bodyDoc = new System.Text.Json.Nodes.JsonObject
        {
            ["model"] = model,
            [tokenParam] = maxTokens,
            ["messages"] = new System.Text.Json.Nodes.JsonArray(
                new System.Text.Json.Nodes.JsonObject { ["role"] = "system", ["content"] = systemPrompt },
                new System.Text.Json.Nodes.JsonObject { ["role"] = "user",   ["content"] = userPrompt })
        };

        var client = _http.CreateClient(ClientName);
        // Azure OpenAI uses the "api-key" header instead of Bearer auth.
        client.DefaultRequestHeaders.Authorization = null;
        if (client.DefaultRequestHeaders.Contains("api-key"))
        {
            client.DefaultRequestHeaders.Remove("api-key");
        }
        client.DefaultRequestHeaders.Add("api-key", apiKey);
        var json = bodyDoc.ToJsonString();
        HttpResponseMessage resp = null;
        try
        {
            resp = await client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception occurred while calling Azure OpenAI API");
            throw new InvalidOperationException("Failed to call Azure OpenAI API", ex);
        }

        if (resp == null)
        {
            _logger.LogError("Azure OpenAI API response is null");
            throw new InvalidOperationException("Azure OpenAI API response is null");
        }

        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct);
            _logger.LogError("Azure OpenAI API error {Status}: {Body}", (int)resp.StatusCode, err);
            throw new InvalidOperationException($"Azure OpenAI API returned {(int)resp.StatusCode}: {err}");
        }

        var raw = await resp.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(raw))
        {
            _logger.LogError("OpenAI API returned empty response body");
            throw new InvalidOperationException("OpenAI API returned empty response body");
        }

        OpenAIResponse apiResp = null;
        try
        {
            apiResp = JsonSerializer.Deserialize<OpenAIResponse>(raw, InOpts);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to deserialize OpenAI API response: {Raw}", raw);
            throw new InvalidOperationException("Failed to deserialize OpenAI API response", ex);
        }

        if (apiResp?.Choices == null || apiResp.Choices.Count == 0 || apiResp.Choices[0]?.Message == null)
        {
            _logger.LogError("OpenAI API response missing choices or message: {Raw}", raw);
            throw new InvalidOperationException("OpenAI API response missing choices or message");
        }

        var text = apiResp.Choices[0].Message.Content;
        if (string.IsNullOrWhiteSpace(text))
        {
            _logger.LogError("No content in OpenAI response: {Raw}", raw);
            throw new InvalidOperationException("No content in OpenAI response");
        }

        // ── COST.Bridge — record AOAI billing event ──────────────────────
        // Prefer exact usage.total_tokens from the API response; fall back to
        // request maxTokens (over-estimate) when the upstream didn't return usage.
        if (_meter is not null)
        {
            var tokens = apiResp.Usage?.TotalTokens > 0 ? apiResp.Usage!.TotalTokens : maxTokens;
            try
            {
                await _meter.RecordAsync(
                    eventId: Guid.NewGuid(),
                    jobId: jobId,
                    language: request.PrimaryLanguage,
                    stage: PipelineStage.Script,
                    category: CostCategory.Script,
                    serviceName: "ScriptService",
                    operation: "aoai.chat",
                    units: tokens,
                    unitType: CostUnits.Tokens,
                    ct: ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "COST.Bridge: meter.RecordAsync failed for Job {JobId}; script flow continues.", jobId);
            }
        }

        return ClaudeScriptService.ParseScript(text, jobId, request, _logger);
    }

    // DTOs for OpenAI
    private sealed class OpenAIRequest
    {
        [JsonPropertyName("model")]      public string Model { get; set; } = string.Empty;
        [JsonPropertyName("max_tokens")] public int    MaxTokens { get; set; }
        [JsonPropertyName("messages")]   public List<OpenAIMessage> Messages { get; set; } = new();
    }
    private sealed class OpenAIMessage
    {
        [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
        [JsonPropertyName("content")] public string Content { get; set; } = string.Empty;
    }
    private sealed class OpenAIResponse
    {
        [JsonPropertyName("choices")] public List<OpenAIChoice>? Choices { get; set; }
        [JsonPropertyName("usage")]   public OpenAIUsage? Usage { get; set; }
    }
    private sealed class OpenAIChoice
    {
        [JsonPropertyName("message")] public OpenAIMessage? Message { get; set; }
    }
    private sealed class OpenAIUsage
    {
        [JsonPropertyName("prompt_tokens")]     public int PromptTokens { get; set; }
        [JsonPropertyName("completion_tokens")] public int CompletionTokens { get; set; }
        [JsonPropertyName("total_tokens")]      public int TotalTokens { get; set; }
    }
    private sealed class ScriptMeta
    {
        [JsonPropertyName("title")] public string Title { get; set; } = string.Empty;
        [JsonPropertyName("description")] public string Description { get; set; } = string.Empty;
        [JsonPropertyName("tags")] public List<string>? Tags { get; set; }
        [JsonPropertyName("thumbnail_text")] public string ThumbnailText { get; set; } = string.Empty;
        [JsonPropertyName("seo_keywords")] public List<string>? SeoKeywords { get; set; }
        [JsonPropertyName("duration_estimate")] public string DurationEstimate { get; set; } = string.Empty;
    }
}
