using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.AI.Translation.Text;
using Polly;
using Polly.Retry;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Cost;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;
using SharedLibrary.Services;
using StackExchange.Redis;

namespace TranslationService.Services;

/// <summary>
/// Translation service using Azure AI Translation with Redis caching and retry logic.
/// Caches translations with key format "trans:{src}:{tgt}:{MD5}" and 24hr TTL.
/// Implements exponential backoff with jitter for 429 rate limit errors.
/// </summary>
public class AzureTranslationService : ITranslationService
{
    // Map Language enum to ISO 639-1 codes for Azure Translation API
    private static readonly Dictionary<SharedLibrary.Enums.Language, string> LanguageToIsoCode = new()
    {
        { SharedLibrary.Enums.Language.English, "en" },
        { SharedLibrary.Enums.Language.Hindi, "hi" },
        { SharedLibrary.Enums.Language.Telugu, "te" },
        { SharedLibrary.Enums.Language.Tamil, "ta" },
        { SharedLibrary.Enums.Language.Kannada, "kn" },
        { SharedLibrary.Enums.Language.Malayalam, "ml" },
        { SharedLibrary.Enums.Language.Bengali, "bn" },
        { SharedLibrary.Enums.Language.Marathi, "mr" },
        { SharedLibrary.Enums.Language.Gujarati, "gu" },
        { SharedLibrary.Enums.Language.Punjabi, "pa" },
        { SharedLibrary.Enums.Language.Odia, "or" }
    };

    // ITranslationService implementation
    public async Task<List<LanguageVariant>> TranslateAllAsync(Script script, CancellationToken ct = default)
    {
        var bulkResult = await TranslateScriptToAllLanguagesAsync(script, ct);
        // Convert BulkTranslationResult to List<LanguageVariant>
        var variants = new List<LanguageVariant>();
        var inputChars = InputCharCount(script);
        foreach (var (lang, translated) in bulkResult.Translations)
        {
            var enumLang = Enum.TryParse<SharedLibrary.Enums.Language>(lang, true, out var l) ? l : SharedLibrary.Enums.Language.English;
            variants.Add(new LanguageVariant
            {
                Language = enumLang,
                TranslatedTitle = translated.Title,
                TranslatedDescription = translated.Description,
                TranslatedTags = translated.Tags,
                TranslatedNarration = translated.NarrationText,
                // ThumbnailPath is not set here; set if needed
            });

            // ── COST.Bridge — one cost event per translated language. English is
            // the source so we skip it (zero billed characters at Azure Translator).
            await RecordTranslationCostAsync(script.JobId, enumLang, inputChars, isSourceLanguage: enumLang == SharedLibrary.Enums.Language.English, ct);
        }
        return variants;
    }

    public async Task<LanguageVariant> TranslateAsync(Script script, SharedLibrary.Enums.Language targetLanguage, CancellationToken ct = default)
    {
        var sourceCode = LanguageToIsoCode[SharedLibrary.Enums.Language.English];
        var targetCode = LanguageToIsoCode.GetValueOrDefault(targetLanguage, targetLanguage.ToString().ToLowerInvariant());
        
        _logger.LogInformation("Translating from {Source} to {Target} (enum: {TargetEnum})", 
            sourceCode, targetCode, targetLanguage);
        
        var translated = await TranslateScriptAsync(script, sourceCode, targetCode, ct);
        var variant = new LanguageVariant
        {
            Language = targetLanguage,
            TranslatedTitle = translated.Title,
            TranslatedDescription = translated.Description,
            TranslatedTags = translated.Tags,
            TranslatedNarration = translated.NarrationText,
            // ThumbnailPath is not set here; set if needed
        };

        // ── COST.Bridge — record one cost event for this single-language call.
        await RecordTranslationCostAsync(script.JobId, targetLanguage, InputCharCount(script),
            isSourceLanguage: targetLanguage == SharedLibrary.Enums.Language.English, ct);

        return variant;
    }

    /// <summary>
    /// Sum of every translated input field's character count. Used as the COST.Bridge
    /// units for Azure Translator (billed per character). Note: cache hits still flow
    /// through this counter — the Redis cache reduces real Azure spend but the meter
    /// over-estimates accordingly. A COST.Refine.x batch will move emission below the
    /// cache to count only true cache-misses.
    /// </summary>
    private static int InputCharCount(Script s) =>
        (s.Title?.Length ?? 0) +
        (s.Description?.Length ?? 0) +
        (s.NarrationText?.Length ?? 0) +
        (s.ThumbnailText?.Length ?? 0) +
        (s.Tags?.Sum(t => t?.Length ?? 0) ?? 0);

    private async Task RecordTranslationCostAsync(Guid jobId, SharedLibrary.Enums.Language language,
        int chars, bool isSourceLanguage, CancellationToken ct)
    {
        if (_meter is null || chars <= 0 || isSourceLanguage) return;
        try
        {
            await _meter.RecordAsync(
                eventId: Guid.NewGuid(),
                jobId: jobId,
                language: language,
                stage: PipelineStage.Translation,
                category: CostCategory.Translation,
                serviceName: "TranslationService",
                operation: "azure.translate",
                units: chars,
                unitType: CostUnits.Characters,
                ct: ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "COST.Bridge: meter.RecordAsync failed for Job {JobId}; translation flow continues.", jobId);
        }
    }
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Target languages for bulk translation (all 10 Indian languages)
    private static readonly string[] TargetLanguages =
    [
        SupportedLanguages.Hindi,
        SupportedLanguages.Telugu,
        SupportedLanguages.Tamil,
        SupportedLanguages.Kannada,
        SupportedLanguages.Malayalam,
        SupportedLanguages.Bengali,
        SupportedLanguages.Marathi,
        SupportedLanguages.Gujarati,
        SupportedLanguages.Odia,
        SupportedLanguages.Punjabi
    ];

    private readonly TextTranslationClient _translationClient;
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<AzureTranslationService> _logger;
    private readonly ResiliencePipeline<string> _retryPipeline;
    private readonly ICostMeter? _meter;

    // Retry configuration
    private const int MaxRetries = 5;
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    public AzureTranslationService(
        IConfiguration config,
        IConnectionMultiplexer redis,
        ILogger<AzureTranslationService> logger,
        ICostMeter? meter = null)
    {
        var key = config["AZURE_TRANSLATOR_KEY"]
            ?? config["Azure:TranslatorKey"]
            ?? throw new InvalidOperationException("AZURE_TRANSLATOR_KEY is not configured.");

        var region = config["Azure:TranslatorRegion"] ?? "eastus";

        _translationClient = new TextTranslationClient(new AzureKeyCredential(key), region);
        _redis = redis;
        _logger = logger;
        _meter = meter;
        
        // Build retry pipeline with exponential backoff and jitter
        _retryPipeline = new ResiliencePipelineBuilder<string>()
            .AddRetry(new RetryStrategyOptions<string>
            {
                MaxRetryAttempts = MaxRetries,
                BackoffType = DelayBackoffType.Exponential,
                Delay = InitialDelay,
                MaxDelay = MaxDelay,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder<string>()
                    .Handle<RequestFailedException>(ex => 
                        ex.Status == 429 || // Too Many Requests
                        ex.Status == 503 || // Service Unavailable
                        ex.Status == 502 || // Bad Gateway
                        ex.Status == 500)   // Internal Server Error
                    .Handle<HttpRequestException>()
                    .Handle<TimeoutException>(),
                OnRetry = args =>
                {
                    var delay = args.RetryDelay;
                    _logger.LogWarning(
                        "Translation retry {Attempt}/{Max} after {Delay}ms. Error: {Error}",
                        args.AttemptNumber + 1, MaxRetries, delay.TotalMilliseconds,
                        args.Outcome.Exception?.Message ?? "Unknown");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    /// <summary>
    /// Translates all text content in a script to all 10 Indian languages.
    /// Returns a BulkTranslationResult with translations keyed by language code.
    /// </summary>
    public async Task<BulkTranslationResult> TranslateScriptToAllLanguagesAsync(
        Script script,
        CancellationToken ct = default)
    {
        // Sanitize user input for logging to prevent log forging
        var safeTitle = script.Title?.Replace("\n", " ").Replace("\r", " ") ?? "(null)";
        _logger.LogInformation(
            "Translating script '{Title}' (Job: {JobId}) to {Count} Indian languages",
            safeTitle, script.JobId, TargetLanguages.Length);

        var result = new BulkTranslationResult();

        // Add English as-is (no translation needed)
        result.Translations[SupportedLanguages.English] = new TranslatedScript
        {
            Title = script.Title ?? string.Empty,
            Description = script.Description ?? string.Empty,
            Tags = [.. script.Tags],
            NarrationText = script.NarrationText ?? string.Empty,
            ThumbnailText = script.ThumbnailText ?? string.Empty
        };

        // Translate to each target language in parallel
        var translationTasks = TargetLanguages.Select(async targetLang =>
        {
            try
            {
                var translated = await TranslateScriptAsync(
                    script, SupportedLanguages.English, targetLang, ct);
                return (targetLang, translated, error: (string?)null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to translate to {Language}", targetLang);
                return (targetLang, translated: (TranslatedScript?)null, error: ex.Message);
            }
        });

        var translations = await Task.WhenAll(translationTasks);

        foreach (var (lang, translated, error) in translations)
        {
            if (translated is not null)
            {
                result.Translations[lang] = translated;
            }
            else
            {
                result.FailedLanguages.Add(lang);
                _logger.LogWarning("Translation to {Language} failed: {Error}", lang, error);
            }
        }

        result.CompletedAt = DateTime.UtcNow;

        _logger.LogInformation(
            "Bulk translation complete. Success: {Success}, Failed: {Failed}",
            result.Translations.Count, result.FailedLanguages.Count);

        return result;
    }

    /// <summary>
    /// Translates a single script to a target language with Redis caching.
    /// </summary>
    public async Task<TranslatedScript> TranslateScriptAsync(
        Script script,
        string sourceLanguage,
        string targetLanguage,
        CancellationToken ct = default)
    {
        var translatedScript = new TranslatedScript();

        // Translate each field with caching
        translatedScript.Title = await TranslateWithCacheAsync(
            script.Title, sourceLanguage, targetLanguage, ct);

        translatedScript.Description = await TranslateWithCacheAsync(
            script.Description, sourceLanguage, targetLanguage, ct);

        translatedScript.NarrationText = await TranslateWithCacheAsync(
            script.NarrationText, sourceLanguage, targetLanguage, ct);

        translatedScript.ThumbnailText = await TranslateWithCacheAsync(
            script.ThumbnailText, sourceLanguage, targetLanguage, ct);

        // Translate tags individually
        var tagTasks = script.Tags.Select(async tag =>
            await TranslateWithCacheAsync(tag, sourceLanguage, targetLanguage, ct));
        translatedScript.Tags = [.. await Task.WhenAll(tagTasks)];

        return translatedScript;
    }

    /// <summary>
    /// Translates text with Redis caching using key format "trans:{src}:{tgt}:{MD5}".
    /// </summary>
    public async Task<string> TranslateWithCacheAsync(
        string text,
        string sourceLanguage,
        string targetLanguage,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return text;

        // Build cache key: trans:{src}:{tgt}:{MD5}
        var textHash = ComputeMD5Hash(text);
        var cacheKey = $"trans:{sourceLanguage}:{targetLanguage}:{textHash}";

        var db = _redis.GetDatabase();

        // Check cache first
        var cached = await db.StringGetAsync(cacheKey);
        if (cached.HasValue)
        {
            _logger.LogDebug("Cache HIT for translation {Key}", cacheKey);
            return cached.ToString();
        }

        _logger.LogDebug("Cache MISS for translation {Key}", cacheKey);

        // Call Azure Translation API with retry pipeline
        var translated = await TranslateTextWithRetryAsync(text, sourceLanguage, targetLanguage, ct);

        // Cache the result with 24hr TTL
        await db.StringSetAsync(cacheKey, translated, CacheTtl);

        return translated;
    }

    /// <summary>
    /// Calls Azure AI Translation API with retry logic for rate limits.
    /// </summary>
    private async Task<string> TranslateTextWithRetryAsync(
        string text,
        string sourceLanguage,
        string targetLanguage,
        CancellationToken ct)
    {
        return await _retryPipeline.ExecuteAsync(async token =>
        {
            return await TranslateTextCoreAsync(text, sourceLanguage, targetLanguage, token);
        }, ct);
    }

    /// <summary>
    /// Core translation logic without retry (called by retry pipeline).
    /// </summary>
    private async Task<string> TranslateTextCoreAsync(
        string text,
        string sourceLanguage,
        string targetLanguage,
        CancellationToken ct)
    {
        try
        {
            var response = await _translationClient.TranslateAsync(
                targetLanguages: [targetLanguage],
                content: [text],
                sourceLanguage: sourceLanguage,
                cancellationToken: ct);

            var result = response.Value;
            if (result.Count > 0 && result[0].Translations.Count > 0)
            {
                return result[0].Translations[0].Text;
            }

            // Sanitize user input for logging to prevent log forging
            var safeText = text.Length > 50
                ? text[..50].Replace("\n", " ").Replace("\r", " ")
                : text.Replace("\n", " ").Replace("\r", " ");
            _logger.LogWarning(
                "Empty translation response for text '{Text}' to {Target}",
                safeText, targetLanguage);
            return text; // Return original if translation failed
        }
        catch (RequestFailedException ex)
        {
            _logger.LogError(ex,
                "Azure Translation API error ({Status}): {Message}",
                ex.Status, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Computes MD5 hash of text for cache key generation.
    /// </summary>
    private static string ComputeMD5Hash(string text)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
