using SharedLibrary.Models;
using Microsoft.Extensions.Logging;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Events;
using SharedLibrary.Models;
using SharedLibrary.Services;

namespace ContentService.Services;

/// <summary>
/// Interface for the full pipeline orchestrator that coordinates all content generation stages.
/// </summary>
public interface IPipelineOrchestrator
{
    /// <summary>
    /// Runs the complete content generation pipeline from script creation through publishing.
    /// </summary>
    /// <param name="request">The script request containing topic, niche, and other parameters.</param>
    /// <param name="cancellationToken">Cancellation token to stop the pipeline.</param>
    /// <returns>The completed pipeline job with all generated assets.</returns>
    Task<PipelineJob> RunFullPipelineAsync(ScriptRequest request, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Processes approval and triggers publishing for an approved job.
    /// </summary>
    /// <param name="jobId">The job ID to process.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task ProcessApprovalAsync(Guid jobId, CancellationToken cancellationToken = default);
}

/// <summary>
/// End-to-end pipeline orchestrator that coordinates all content generation stages.
/// Manages the 12-step workflow from script generation through YouTube publishing.
/// </summary>
public class PipelineOrchestrator : IPipelineOrchestrator
{
    private readonly IPipelineService _pipelineService;
    private readonly IContentGenerationService _contentGenerationService;
    private readonly IEventBus _eventBus;
    private readonly ILogger<PipelineOrchestrator> _logger;

    // Placeholder service interfaces - these will be injected when their services are implemented
    // private readonly IMediaService _mediaService;
    // private readonly ITranslationService _translationService;
    // private readonly IThumbnailService _thumbnailService;
    // private readonly IYouTubeUploadService _youtubeService;

    public PipelineOrchestrator(
        IPipelineService pipelineService,
        IContentGenerationService contentGenerationService,
        IEventBus eventBus,
        ILogger<PipelineOrchestrator> logger)
    {
        _pipelineService = pipelineService;
        _contentGenerationService = contentGenerationService;
        _eventBus = eventBus;
        _logger = logger;
    }

    /// <summary>
    /// Runs the complete 12-step content generation pipeline:
    /// 1) Create PipelineJob Draft
    /// 2) ContentService → Claude generates script + Character Bible + scenes → ScriptGenerated
    /// 3) MediaService → GPT Image 1.5 generates character reference portraits → CharacterRefsGenerated
    /// 4) MediaService → GPT Image Edits API generates scene images with character refs, 2 variants per scene → ImagesGenerated
    /// 5) TranslationService → translate to 10 languages → TranslationComplete
    /// 6) MediaService → Sarvam TTS generates 11 narrations → NarrationGenerated
    /// 7) MediaService → Pixabay BGM selection → BGMSelected
    /// 8) MediaService → FFmpeg mix audio for each language → AudioMixed
    /// 9) MediaService → Shotstack renders 11 unique videos (assigned variants per ChannelVariantMap) → VideosRendered
    /// 10) ThumbnailService → 11 unique-layout thumbnails → ThumbnailsReady
    /// 11) Set InReview → wait for approval
    /// 12) On Approved → YouTubeUploadService → staggered upload across 11 channels with AI disclosure → Published
    /// </summary>
    public async Task<PipelineJob> RunFullPipelineAsync(ScriptRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting full pipeline for topic: {Topic}, niche: {Niche}", request.Topic, request.Niche);

        // ══════════════════════════════════════════════════════════════════════
        // Step 1: Create PipelineJob in Draft status
        // ══════════════════════════════════════════════════════════════════════
        var createJobRequest = new CreateJobRequest
        {
            Topic = request.Topic,
            Niche = MapContentNicheToNiche(request.Niche),
            ToneStyle = request.ToneStyle
        };
        
        var job = await _pipelineService.StartJobAsync(createJobRequest);
        _logger.LogInformation("Created pipeline job {JobId} in Draft status", job.Id);

        try
        {
            // ══════════════════════════════════════════════════════════════════════
            // Step 2: Generate Script + Character Bible + Scenes via Claude
            // ══════════════════════════════════════════════════════════════════════
            job = await GenerateScriptAsync(job, request, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 3: Generate Character Reference Portraits (GPT Image 1.5)
            // ══════════════════════════════════════════════════════════════════════
            job = await GenerateCharacterReferencesAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 4: Generate Scene Images with Character Refs (2 variants per scene)
            // ══════════════════════════════════════════════════════════════════════
            job = await GenerateSceneImagesAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 5: Translate to 10 languages (11 total including English)
            // ══════════════════════════════════════════════════════════════════════
            job = await TranslateContentAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 6: Generate Narration Audio (Sarvam TTS for 11 languages)
            // ══════════════════════════════════════════════════════════════════════
            job = await GenerateNarrationAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 7: Select Background Music (Pixabay based on niche/mood)
            // ══════════════════════════════════════════════════════════════════════
            job = await SelectBackgroundMusicAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 8: Mix Audio (FFmpeg: narration + BGM with ducking)
            // ══════════════════════════════════════════════════════════════════════
            job = await MixAudioAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 9: Render Videos (Shotstack: 11 videos with variant assignment)
            // ══════════════════════════════════════════════════════════════════════
            job = await RenderVideosAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 10: Generate Thumbnails (11 unique layouts)
            // ══════════════════════════════════════════════════════════════════════
            job = await GenerateThumbnailsAsync(job, cancellationToken);

            // ══════════════════════════════════════════════════════════════════════
            // Step 11: Set InReview status and wait for approval
            // ══════════════════════════════════════════════════════════════════════
            job = await SetInReviewAsync(job, cancellationToken);

            _logger.LogInformation("Pipeline job {JobId} is now InReview awaiting approval", job.Id);
            return job;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pipeline failed for job {JobId} at status {Status}", job.Id, job.ContentStatus);
            await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.Failed, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Step 12: Process approval and trigger staggered YouTube uploads.
    /// Called when a job is approved via the review workflow.
    /// </summary>
    public async Task ProcessApprovalAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _pipelineService.GetJobAsync(jobId);
        if (job == null)
        {
            _logger.LogWarning("Job {JobId} not found for approval processing", jobId);
            return;
        }

        if (job.ContentStatus != ContentStatus.Approved)
        {
            _logger.LogWarning("Job {JobId} is not approved (status: {Status})", jobId, job.ContentStatus);
            return;
        }

        _logger.LogInformation("Processing approved job {JobId} for publishing", jobId);

        // ══════════════════════════════════════════════════════════════════════
        // Step 12: YouTube Upload with staggered timing and AI disclosure
        // ══════════════════════════════════════════════════════════════════════
        await PublishToYouTubeAsync(job, cancellationToken);
    }

    #region Pipeline Stage Implementations

    /// <summary>
    /// Step 2: Generate script using Claude via ContentGenerationService.
    /// </summary>
    private async Task<PipelineJob> GenerateScriptAsync(PipelineJob job, ScriptRequest request, CancellationToken ct)
    {
        _logger.LogInformation("Step 2: Generating script for job {JobId}", job.Id);

        var generatedScript = await _contentGenerationService.GenerateAsync(request, ct);

        // Map GeneratedScript to Script model
        var script = new Script
        {
            Id = generatedScript.ScriptId,
            JobId = job.Id,
            Title = generatedScript.Title,
            Description = generatedScript.Description,
            Tags = generatedScript.Tags,
            ThumbnailText = generatedScript.ThumbnailText,
            SEOKeywords = generatedScript.SEOKeywords,
            DurationEstimate = generatedScript.DurationEstimate,
            NarrationText = generatedScript.NarrationText,
            CreatedAt = generatedScript.GeneratedAt
        };

        job.Script = script;
        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.ScriptGenerated);

        // Publish ScriptGeneratedEvent
        await _eventBus.PublishAsync(new ScriptGeneratedEvent
        {
            JobId = job.Id,
            Script = script,
            GeneratedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 2 complete: Script generated for job {JobId}", job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 3: Generate character reference portraits using GPT Image 1.5.
    /// </summary>
    private async Task<PipelineJob> GenerateCharacterReferencesAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 3: Generating character references for job {JobId}", job.Id);

        // TODO: Integrate with MediaService when implemented
        // For now, create placeholder character references based on script
        var characterReferences = new List<CharacterReference>();
        
        // This will be replaced with actual GPT Image 1.5 generation
        // The MediaService will:
        // 1. Extract character descriptions from the script's Character Bible
        // 2. Generate one portrait per character using GPT Image 1.5
        // 3. Store references for use in scene image generation

        job.CharacterReferences = characterReferences;
        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.CharacterRefsGenerated);

        // Publish CharacterRefsReadyEvent
        await _eventBus.PublishAsync(new CharacterRefsReadyEvent
        {
            JobId = job.Id,
            CharacterReferences = characterReferences,
            GeneratedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 3 complete: Character references generated for job {JobId}", job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 4: Generate scene images with 2 variants per scene using GPT Image Edits API.
    /// </summary>
    private async Task<PipelineJob> GenerateSceneImagesAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 4: Generating scene images for job {JobId}", job.Id);

        // TODO: Integrate with MediaService when implemented
        // The MediaService will:
        // 1. Use GPT Image Edits API with character reference conditioning
        // 2. Generate 2 variants per scene for A/B testing
        // 3. Store images organized by variant number

        job.SceneImagesByVariant = new Dictionary<int, List<SceneImageResult>>
        {
            [1] = [],
            [2] = []
        };

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.ImagesGenerated);

        // Publish ImagesGeneratedEvent
        await _eventBus.PublishAsync(new ImagesGeneratedEvent
        {
            JobId = job.Id,
            SceneImagesByVariant = job.SceneImagesByVariant,
            GeneratedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 4 complete: Scene images generated for job {JobId}", job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 5: Translate content to 10 additional languages.
    /// </summary>
    private async Task<PipelineJob> TranslateContentAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 5: Translating content for job {JobId}", job.Id);

        // TODO: Integrate with TranslationService when implemented
        // The TranslationService will:
        // 1. Take the English master script
        // 2. Translate to 10 Indian languages (Hindi, Tamil, Telugu, etc.)
        // 3. Create LanguageVariant records for each translation

        var targetLanguages = new[] 
        { 
            Language.Hindi, Language.Tamil, Language.Telugu, Language.Kannada,
            Language.Malayalam, Language.Bengali, Language.Marathi, Language.Gujarati,
            Language.Punjabi, Language.Odia
        };

        foreach (var language in targetLanguages)
        {
            job.LanguageVariants.Add(new LanguageVariant
            {
                Id = Guid.NewGuid(),
                JobId = job.Id,
                Language = language,
                TranslatedNarration = string.Empty, // Will be populated by TranslationService
                UpdatedAt = DateTime.UtcNow
            });
        }

        // Add English as the base variant
        job.LanguageVariants.Add(new LanguageVariant
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            Language = Language.English,
            TranslatedNarration = job.Script?.NarrationText ?? string.Empty,
            UpdatedAt = DateTime.UtcNow
        });

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.TranslationComplete);

        // Publish TranslationCompleteEvent
        await _eventBus.PublishAsync(new TranslationCompleteEvent
        {
            JobId = job.Id,
            TranslatedVariants = job.LanguageVariants,
            CompletedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 5 complete: Translation to {Count} languages for job {JobId}", 
            job.LanguageVariants.Count, job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 6: Generate narration audio using Sarvam TTS.
    /// </summary>
    private async Task<PipelineJob> GenerateNarrationAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 6: Generating narration for job {JobId}", job.Id);

        // TODO: Integrate with MediaService (Sarvam TTS) when implemented
        // The MediaService will:
        // 1. Generate voice narration for each of the 11 language variants
        // 2. Use Sarvam's multi-language Indian voice synthesis
        // 3. Store audio files and update LanguageVariant.NarrationAudioUrl

        var narrationResults = new List<NarrationResult>();
        foreach (var variant in job.LanguageVariants)
        {
            narrationResults.Add(new NarrationResult
            {
                LanguageVariantId = variant.Id,
                Language = variant.Language,
                AudioFilePath = string.Empty, // Will be populated by MediaService
                DurationSeconds = 0
            });
        }

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.NarrationGenerated);

        // Publish NarrationGeneratedEvent
        await _eventBus.PublishAsync(new NarrationGeneratedEvent
        {
            JobId = job.Id,
            NarrationResults = narrationResults,
            GeneratedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 6 complete: Narration generated for {Count} languages for job {JobId}", 
            narrationResults.Count, job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 7: Select background music from Pixabay based on niche and mood.
    /// </summary>
    private async Task<PipelineJob> SelectBackgroundMusicAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 7: Selecting BGM for job {JobId}", job.Id);

        // TODO: Integrate with MediaService (Pixabay) when implemented
        // The MediaService will:
        // 1. Query Pixabay API based on niche and mood keywords
        // 2. Select appropriate royalty-free background music
        // 3. Download and store the track

        var bgmTrackId = $"pixabay-{Guid.NewGuid():N}";
        var bgmUrl = string.Empty; // Will be populated by MediaService

        job.CurrentBGMTrackId = bgmTrackId;
        job.CurrentBGMUrl = bgmUrl;

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.BGMSelected);

        // Publish BGMSelectedEvent
        await _eventBus.PublishAsync(new BGMSelectedEvent
        {
            JobId = job.Id,
            TrackId = bgmTrackId,
            TrackUrl = bgmUrl,
            TrackName = "Placeholder BGM",
            DurationSeconds = 0,
            SelectedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 7 complete: BGM selected for job {JobId}", job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 8: Mix audio using FFmpeg (narration + BGM with ducking).
    /// </summary>
    private async Task<PipelineJob> MixAudioAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 8: Mixing audio for job {JobId}", job.Id);

        // TODO: Integrate with MediaService (FFmpeg) when implemented
        // The MediaService will:
        // 1. For each language variant, mix narration with BGM
        // 2. Apply audio ducking so BGM is quieter during narration
        // 3. Output mixed audio files for video rendering

        var mixResults = new List<SharedLibrary.Models.AudioMixResult>();
        foreach (var variant in job.LanguageVariants)
        {
            mixResults.Add(new SharedLibrary.Models.AudioMixResult
            {
                LanguageVariantId = variant.Id.ToString(),
                Language = variant.Language.ToString(),
                MixedAudioFilePath = string.Empty, // Will be populated by MediaService
                DurationSeconds = 0
            });
        }

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.AudioMixed);

        // Publish AudioMixedEvent
        await _eventBus.PublishAsync(new AudioMixedEvent
        {
            JobId = job.Id,
            MixResults = mixResults.Select(m => new SharedLibrary.Events.AudioMixResult
            {
                LanguageVariantId = Guid.TryParse(m.LanguageVariantId, out var g) ? g : Guid.Empty,
                Language = Enum.TryParse<SharedLibrary.Enums.Language>(m.Language, out var lang) ? lang : SharedLibrary.Enums.Language.English,
                MixedAudioFilePath = m.MixedAudioFilePath,
            }).ToList(),
            MixedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 8 complete: Audio mixed for {Count} languages for job {JobId}", 
            mixResults.Count, job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 9: Render videos using Shotstack (11 videos with channel variant assignment).
    /// </summary>
    private async Task<PipelineJob> RenderVideosAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 9: Rendering videos for job {JobId}", job.Id);

        // TODO: Integrate with MediaService (Shotstack) when implemented
        // The MediaService will:
        // 1. For each language, use Shotstack to combine:
        //    - Scene images (from assigned variant per ChannelVariantMap)
        //    - Mixed audio
        //    - Watermarks and overlays
        // 2. Render 11 unique videos with slight variations for duplicate-content protection

        var renderResults = new List<VideoRenderResult>();
        foreach (var variant in job.LanguageVariants)
        {
            var videoUrl = string.Empty; // Will be populated by MediaService
            renderResults.Add(new VideoRenderResult
            {
                LanguageVariantId = variant.Id,
                Language = variant.Language,
                VideoUrl = videoUrl,
                Resolution = "1080p",
                FileSizeBytes = 0,
                DurationSeconds = 0
            });

            // Update the dubbed video URL in the job
            job.DubbedVideoUrls[variant.Language.ToString()] = videoUrl;
        }

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.VideosRendered);

        // Publish VideosRenderedEvent
        await _eventBus.PublishAsync(new VideosRenderedEvent
        {
            JobId = job.Id,
            RenderResults = renderResults,
            RenderedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 9 complete: {Count} videos rendered for job {JobId}", 
            renderResults.Count, job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 10: Generate thumbnails (11 unique layouts).
    /// </summary>
    private async Task<PipelineJob> GenerateThumbnailsAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 10: Generating thumbnails for job {JobId}", job.Id);

        // TODO: Integrate with ThumbnailService when implemented
        // The ThumbnailService will:
        // 1. Generate 11 unique thumbnail layouts
        // 2. Apply language-specific text overlays
        // 3. Ensure variety to avoid duplicate-content detection

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.ThumbnailsReady);

        _logger.LogInformation("Step 10 complete: Thumbnails generated for job {JobId}", job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 11: Set job to InReview status awaiting approval.
    /// </summary>
    private async Task<PipelineJob> SetInReviewAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 11: Setting job {JobId} to InReview", job.Id);

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.InReview);

        _logger.LogInformation("Step 11 complete: Job {JobId} is now awaiting review", job.Id);
        return (await _pipelineService.GetJobAsync(job.Id))!;
    }

    /// <summary>
    /// Step 12: Publish to YouTube with staggered uploads and AI disclosure.
    /// </summary>
    private async Task PublishToYouTubeAsync(PipelineJob job, CancellationToken ct)
    {
        _logger.LogInformation("Step 12: Publishing to YouTube for job {JobId}", job.Id);

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.Publishing);

        // TODO: Integrate with YouTubeUploadService when implemented
        // The YouTubeUploadService will:
        // 1. Upload videos to 11 different YouTube channels (one per language)
        // 2. Apply staggered upload timing to avoid rate limits
        // 3. Add AI disclosure to all video descriptions
        // 4. Set localized metadata (title, description, tags)

        var publicationResults = new List<PublicationResult>();
        foreach (var variant in job.LanguageVariants)
        {
            // Simulate staggered upload timing
            await Task.Delay(TimeSpan.FromSeconds(1), ct);

            publicationResults.Add(new PublicationResult
            {
                LanguageVariantId = variant.Id,
                Language = variant.Language,
                IsPublished = true,
                Platform = "YouTube",
                PlatformVideoId = string.Empty, // Will be populated by YouTubeUploadService
                PublishedUrl = string.Empty, // Will be populated by YouTubeUploadService
                PublishedAt = DateTime.UtcNow
            });
        }

        await _pipelineService.UpdateStatusAsync(job.Id, ContentStatus.Published);

        // Publish PublishedEvent
        await _eventBus.PublishAsync(new PublishedEvent
        {
            JobId = job.Id,
            PublicationResults = publicationResults,
            PublishedAt = DateTime.UtcNow
        }, ct);

        _logger.LogInformation("Step 12 complete: {Count} videos published for job {JobId}", 
            publicationResults.Count, job.Id);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Maps ContentNiche enum from ContentService to Niche enum from SharedLibrary.
    /// </summary>
    private static Niche MapContentNicheToNiche(ContentNiche contentNiche)
    {
        return contentNiche switch
        {
            ContentNiche.HinduPhilosophy => Niche.HinduPhilosophy,
            ContentNiche.Vedas => Niche.VedasAndUpanishads,
            ContentNiche.IndianHistory => Niche.IndianHistory,
            ContentNiche.MoralStories => Niche.MoralStories,
            ContentNiche.TechForBharat => Niche.TechForBharat,
            _ => Niche.HinduPhilosophy
        };
    }

    #endregion
}
