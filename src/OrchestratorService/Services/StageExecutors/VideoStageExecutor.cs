using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services.Cinematic;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;
using SharedLibrary.RenderEngines;

namespace OrchestratorService.Services.StageExecutors;

/// <summary>
/// Video stage executor - generates video content.
/// Supports scene-level regeneration and partial updates.
/// </summary>
public class VideoStageExecutor : BaseStageExecutor
{
    private readonly PipelineDbContext _db;
    private readonly PipelineHttpClients _httpClients;
    private readonly IVersioningService _versioningService;
    private readonly IRenderEnginePlanner _renderPlanner;

    public VideoStageExecutor(
        PipelineDbContext db,
        PipelineHttpClients httpClients,
        IVersioningService versioningService,
        IRenderEnginePlanner renderPlanner,
        ILogger<VideoStageExecutor> logger) : base(logger)
    {
        _db = db;
        _httpClients = httpClients;
        _versioningService = versioningService;
        _renderPlanner = renderPlanner;
    }

    public override PipelineStage Stage => PipelineStage.Video;
    
    /// <summary>
    /// Video does not require explicit approval - auto-proceeds.
    /// Quality review happens at the Review stage.
    /// </summary>
    public override bool RequiresApproval => false;

    public override async Task<bool> ValidatePrerequisitesAsync(Guid languageJobId, CancellationToken ct = default)
    {
        var languageJob = await _db.LanguageJobs
            .FirstOrDefaultAsync(lj => lj.Id == languageJobId, ct);

        if (languageJob == null)
            return false;

        // Video requires voice to be complete
        return languageJob.VoiceStatus == StageStatus.Completed;
    }

    public override async Task<StageExecutionResult> ExecuteAsync(StageExecutionContext context, CancellationToken ct = default)
    {
        Logger.LogInformation("Executing video generation. LanguageJobId={LanguageJobId}, Language={Language}", 
            context.LanguageJobId, context.Language);

        try
        {
            // Get the voice output
            var output = await _db.LanguageJobOutputs
                .FirstOrDefaultAsync(o => o.LanguageJobId == context.LanguageJobId && o.IsActive, ct)
                ?? throw new InvalidOperationException($"No voice output found for language job {context.LanguageJobId}");

            if (string.IsNullOrEmpty(output.VoiceFilePath))
            {
                return StageExecutionResult.Failed("NO_VOICE", "Voice file not available for video generation");
            }

            // ── RM.6: planner-driven render-mode selection ───────────────────────
            // The planner is the SINGLE source of truth for which mode wins.  It
            // honors user override, falls back to job preference, ML signal,
            // complexity gates, queue health, and finally a safe default.
            // Replaces the legacy inline `useCinematic = renderMode.IsCinematic()`
            // branch (per ADR-0002 + RM.5/6 in BHARAT_PIPELINE_TRACKER.md).
            var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == context.JobId, ct);
            var plannerInput = new RenderModePlannerInput(
                JobId:               context.JobId,
                SceneNumber:         null,
                UserOverride:        null,                  // wired in by API at job-create (RM.8)
                JobPreference:       job?.RenderModes,
                MlSuggestion:        null,                  // wired in at MLN.x
                MlConfidence:        null,
                BlenderQueueHealth:  null,                  // wired in at BL.x
                Complexity:          null);                 // wired in at INTEL.3 head 0
            var decision = await _renderPlanner.SelectAsync(plannerInput, ct);
            var renderMode = decision.Mode;
            var useCinematic = renderMode.IsCinematic();
            Logger.LogInformation(
                "RenderMode planner decided: Mode={Mode} via {Source} (conf={Confidence:F2}). Rationale: {Rationale}",
                decision.Mode, decision.Source, decision.Confidence, decision.Rationale);

            // Get the script/translation for scenes and title
            // CRITICAL FIX: Use language to determine source, NOT IsPrimaryLanguage flag
            // English uses the original script; all other languages use translated content
            string? scenesJson = null;
            string? title = null;
            string? narrationText = null;
            bool useOriginalScript = context.Language == Language.English;
            
            if (useOriginalScript)
            {
                var scriptVersion = await _versioningService.GetActiveScriptVersionAsync(context.JobId, ct);
                scenesJson = scriptVersion?.ScenesJson;
                title = scriptVersion?.Title;
                narrationText = scriptVersion?.NarrationText;
                Logger.LogDebug("Using original English content for video. JobId={JobId}", context.JobId);
            }
            else
            {
                var translationVersion = await _versioningService.GetActiveTranslationVersionAsync(context.LanguageJobId, ct);
                scenesJson = translationVersion?.TranslatedScenesJson;
                title = translationVersion?.TranslatedTitle;
                narrationText = translationVersion?.TranslatedNarration;
                Logger.LogInformation("Using translated content for {Language}. Title='{Title}', LanguageJobId={LanguageJobId}", 
                    context.Language, title, context.LanguageJobId);
            }

            // ── X3.0: unified cinematic ffmpeg path ──────────────────────────────
            // ALL 2D render modes (Slideshow, Cinematic2D, Parallax2_5D) flow through
            // CinematicRenderService's ffmpeg pipeline. CinematicRenderIRBuilder produces
            // a basic Ken-Burns IR which equals slideshow when parallax is muted, so the
            // legacy "VideoService slideshow" fallback (which has not existed since CL.1)
            // is replaced with this single path. Failure here is a hard stage failure —
            // there is no longer a second-tier renderer to fall back to.
            //
            // 3D modes (Premium3D, Mythological, BlenderParametric, BlenderAutoDirected)
            // bypass this stage entirely via the planner — see ADR-0002 / RM.6.
            _ = useCinematic; // planner decision is informational here; path is unified
            try
            {
                var cinematicResult = await TryCinematicDispatchAsync(
                    context, job!, output, narrationText, ct);
                if (cinematicResult != null)
                {
                    Logger.LogInformation(
                        "Render completed via cinematic ffmpeg path. Mode={Mode}, LanguageJobId={LanguageJobId}, OutputPath={OutputPath}",
                        renderMode, context.LanguageJobId, cinematicResult.VideoFilePath);
                    return StageExecutionResult.Succeeded(cinematicResult.CostUsd, new Dictionary<string, object>
                    {
                        { "VideoFilePath", cinematicResult.VideoFilePath },
                        { "DurationSeconds", cinematicResult.DurationSeconds ?? 0 },
                        { "Resolution", cinematicResult.Resolution ?? "1080p" },
                        { "RenderMode", renderMode.ToString() }
                    });
                }

                Logger.LogError(
                    "Cinematic dispatch returned null. Mode={Mode}, JobId={JobId}, LanguageJobId={LanguageJobId}",
                    renderMode, context.JobId, context.LanguageJobId);
                return StageExecutionResult.Failed(
                    "VIDEO_GENERATION_FAILED",
                    $"Cinematic render dispatch returned no result for mode {renderMode}.");
            }
            catch (Exception cex)
            {
                Logger.LogError(cex,
                    "Cinematic dispatch threw. Mode={Mode}, JobId={JobId}, LanguageJobId={LanguageJobId}",
                    renderMode, context.JobId, context.LanguageJobId);
                return StageExecutionResult.Failed("VIDEO_GENERATION_FAILED", cex.Message);
            }
        }
        catch (HttpRequestException ex)
        {
            var errorCode = GetErrorCode(ex);
            Logger.LogError(ex, "Video generation HTTP error. LanguageJobId={LanguageJobId}, ErrorCode={ErrorCode}", 
                context.LanguageJobId, errorCode);
            
            // Video rendering can take a long time - use longer retry delays
            if (errorCode == "TIMEOUT" || errorCode == "GATEWAY_TIMEOUT")
            {
                return StageExecutionResult.Failed(errorCode, ex.Message, true, 300); // 5 minute retry
            }
            
            return StageExecutionResult.Failed(errorCode, ex.Message, errorCode == "429" || errorCode == "SERVICE_UNAVAILABLE");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Video generation failed. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return StageExecutionResult.Failed("EXCEPTION", ex.Message);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // V3.1 CINEMATIC DISPATCH — helpers
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Generates scene images via MediaService, builds a RenderIR, submits it to
    /// CinematicRenderService, and polls until Succeeded/Failed. Returns the final
    /// cinematic result, or <c>null</c> if the caller should fall back to slideshow.
    /// </summary>
    private async Task<VideoGenerationResult?> TryCinematicDispatchAsync(
        StageExecutionContext context,
        PipelineJob job,
        LanguageJobOutputEntity output,
        string? narrationText,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(narrationText))
        {
            Logger.LogWarning("Cinematic skipped: narration text is empty. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return null;
        }
        if (string.IsNullOrWhiteSpace(output.VoiceFilePath) || (output.VoiceDurationSeconds ?? 0) <= 0)
        {
            Logger.LogWarning("Cinematic skipped: voice file or duration missing. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return null;
        }

        var voiceDurationSec = output.VoiceDurationSeconds!.Value;
        var scenes = SplitNarrationIntoScenes(narrationText, voiceDurationSec);
        if (scenes.Count == 0)
        {
            Logger.LogWarning("Cinematic skipped: scene splitter produced 0 scenes. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return null;
        }

        var contentNiche = MapNiche(job.Niche);
        var visualArtStyle = string.IsNullOrWhiteSpace(job.ToneStyle)
            ? "Traditional Indian painting, cinematic lighting, rich color"
            : job.ToneStyle;
        var languageCode = context.Language.ToString().ToLowerInvariant();

        Logger.LogInformation(
            "Cinematic: generating {SceneCount} scene images. LanguageJobId={LanguageJobId}, Niche={Niche}",
            scenes.Count, context.LanguageJobId, contentNiche);

        var sceneImages = await _httpClients.GenerateSceneImagesAsync(
            scenes, visualArtStyle, contentNiche, context.JobId, languageCode, ct);

        if (sceneImages == null || sceneImages.Count == 0)
        {
            Logger.LogWarning("Cinematic: scene image generation returned 0 results. LanguageJobId={LanguageJobId}", context.LanguageJobId);
            return null;
        }

        // Build RenderIR and dispatch
        // Bug #9 fix — try to attach a BGM track. SelectBgmTrackAsync returns
        // null if the library is empty / service unreachable; in that case the
        // builder just omits the music lane (back-compat with the old behaviour).
        var bgmFilePath = await _httpClients.SelectBgmTrackAsync(
            niche:       contentNiche.ToString(),
            mood:        null,
            durationSec: voiceDurationSec,
            ct:          ct);
        if (!string.IsNullOrWhiteSpace(bgmFilePath))
        {
            Logger.LogInformation("Cinematic: BGM attached. Track={Bgm} JobId={JobId}", bgmFilePath, context.JobId);
        }
        else
        {
            Logger.LogInformation("Cinematic: rendering without BGM. JobId={JobId}", context.JobId);
        }

        var ir = CinematicRenderIRBuilder.Build(sceneImages, output.VoiceFilePath!, voiceDurationSec, bgmFilePath: bgmFilePath);

        Logger.LogInformation(
            "Cinematic: submitting RenderIR. JobId={JobId}, Scenes={SceneCount}, VoiceDuration={Duration}s",
            context.JobId, sceneImages.Count, voiceDurationSec);

        // §H-6 — bind character portraits as deterministic asset Guids so the
        // cinematic renderer can resolve them. Returns null when no bindable
        // refs exist, preserving the prior assetIds: null fallback exactly.
        var assetIds = CharacterAssetBinder.Bind(context.JobId, job.CharacterReferences);
        if (assetIds is { Count: > 0 })
        {
            Logger.LogInformation(
                "Cinematic: bound {AssetCount} character asset ids. JobId={JobId}",
                assetIds.Count, context.JobId);
        }

        var dispatch = await _httpClients.SubmitCinematicRenderAsync(context.JobId, ir, assetIds, ct);
        if (dispatch == null || dispatch.RenderId == Guid.Empty)
        {
            Logger.LogWarning("Cinematic: dispatch returned no RenderId. JobId={JobId}", context.JobId);
            return null;
        }

        // Poll every 5s for up to 45 minutes
        var deadline = DateTime.UtcNow.AddMinutes(45);
        CinematicRenderJobStatus? latest = null;
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            latest = await _httpClients.GetCinematicRenderStatusAsync(dispatch.RenderId, ct);
            if (latest == null) continue;

            if (latest.IsSucceeded)
            {
                if (string.IsNullOrWhiteSpace(latest.OutputPath))
                {
                    Logger.LogWarning("Cinematic: Succeeded but OutputPath is empty. RenderId={RenderId}", dispatch.RenderId);
                    return null;
                }

                // Persist on LanguageJobOutput
                output.VideoFilePath = latest.OutputPath;
                output.VideoUrl = BuildVideoUrl(latest.OutputPath);
                output.VideoDurationSeconds = voiceDurationSec;
                output.VideoResolution = "1920x1080";
                output.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);

                return new VideoGenerationResult
                {
                    VideoFilePath   = latest.OutputPath,
                    VideoUrl        = output.VideoUrl,
                    DurationSeconds = voiceDurationSec,
                    Resolution      = "1920x1080",
                    CostUsd         = 0m // cost attribution happens at MediaService/CinematicRenderService layer
                };
            }
            if (latest.IsFailed)
            {
                Logger.LogError("Cinematic render Failed. RenderId={RenderId}, Error={Error}", dispatch.RenderId, latest.Error);
                return null;
            }
            Logger.LogDebug("Cinematic poll: RenderId={RenderId}, Status={Status}, Progress={Pct}%",
                dispatch.RenderId, latest.StatusName, latest.ProgressPercent);
        }

        Logger.LogError("Cinematic render timed out after 45 minutes. RenderId={RenderId}", dispatch.RenderId);
        return null;
    }

    /// <summary>
    /// Splits narration text into 6–12 scenes of roughly equal duration.
    /// Prefers [SECTION_*] markers if present; else splits by sentence count.
    /// </summary>
    private static List<SceneDescription> SplitNarrationIntoScenes(string narration, double totalDurationSec)
    {
        const int MinScenes = 6;
        const int MaxScenes = 12;

        // 1) If [SECTION_*] markers exist, split on them.
        var blocks = System.Text.RegularExpressions.Regex
            .Split(narration, @"\[SECTION_[^\]]*\]", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            .Select(b => b.Trim())
            .Where(b => b.Length > 20)
            .ToList();

        // 2) Fallback: split by sentences into ~N chunks.
        if (blocks.Count < MinScenes)
        {
            var sentences = System.Text.RegularExpressions.Regex
                .Split(narration, @"(?<=[\.\!\?।])\s+")
                .Select(s => s.Trim())
                .Where(s => s.Length > 10)
                .ToList();

            if (sentences.Count == 0) return new List<SceneDescription>();

            var target = Math.Clamp(Math.Max(MinScenes, sentences.Count / 4), MinScenes, MaxScenes);
            var chunkSize = Math.Max(1, sentences.Count / target);
            blocks = new List<string>();
            for (int i = 0; i < sentences.Count; i += chunkSize)
            {
                var slice = sentences.Skip(i).Take(chunkSize);
                blocks.Add(string.Join(" ", slice));
                if (blocks.Count == target - 1)
                {
                    // absorb remainder into final block
                    blocks.Add(string.Join(" ", sentences.Skip(i + chunkSize)));
                    break;
                }
            }
            blocks = blocks.Where(b => !string.IsNullOrWhiteSpace(b)).ToList();
        }

        if (blocks.Count > MaxScenes)
        {
            // Merge excess blocks into the last one to cap at MaxScenes
            var head = blocks.Take(MaxScenes - 1).ToList();
            var tail = string.Join(" ", blocks.Skip(MaxScenes - 1));
            head.Add(tail);
            blocks = head;
        }

        var perSceneSec = (int)Math.Max(2, totalDurationSec / Math.Max(1, blocks.Count));
        var result = new List<SceneDescription>(blocks.Count);
        for (int i = 0; i < blocks.Count; i++)
        {
            result.Add(new SceneDescription
            {
                SceneNumber       = i + 1,
                NarrationSegment  = blocks[i],
                VisualDescription = blocks[i], // GPTImageSceneService will embellish
                DurationSeconds   = perSceneSec,
                BGMVolumeLevel    = 0.25,
                CameraAngle       = "cinematic wide with subtle push-in",
                LightingMood      = "warm golden-hour, soft volumetric light",
                Mood              = MoodKeyword.Contemplative
            });
        }
        return result;
    }

    /// <summary>
    /// Maps the richer <see cref="Niche"/> enum to the narrower <see cref="ContentNiche"/>
    /// expected by MediaService. Values 5–7 fold into the closest available category.
    /// </summary>
    private static ContentNiche MapNiche(Niche n) => n switch
    {
        Niche.HinduPhilosophy    => ContentNiche.HinduPhilosophy,
        Niche.VedasAndUpanishads => ContentNiche.Vedas,
        Niche.IndianHistory      => ContentNiche.IndianHistory,
        Niche.MoralStories       => ContentNiche.MoralStories,
        Niche.TechForBharat      => ContentNiche.TechForBharat,
        Niche.HinduScriptureLongForm => ContentNiche.HinduPhilosophy,
        Niche.SocialInspiration  => ContentNiche.MoralStories,
        Niche.IndianCulture      => ContentNiche.IndianHistory,
        _                        => ContentNiche.HinduPhilosophy
    };

    /// <summary>
    /// Build a browser-reachable URL for a cinematic output file.
    /// Convention: files land in <c>/app/media/render/{id}.mp4</c>; MediaService
    /// serves them under <c>/api/media/render/{file}</c> (see <c>MediaFileController</c>).
    /// The client reaches that via ApiGateway's <c>/api/media/{everything}</c> route.
    /// </summary>
    private static string? BuildVideoUrl(string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath)) return null;
        var fileName = Path.GetFileName(outputPath);
        return string.IsNullOrWhiteSpace(fileName) ? null : $"/api/media/render/{fileName}";
    }

    /// <summary>
    /// Regenerate specific scenes without recreating the entire video.
    /// </summary>
    public async Task<StageExecutionResult> RegenerateSceneAsync(
        StageExecutionContext context, 
        int sceneNumber,
        string? feedback,
        CancellationToken ct = default)
    {
        context.Metadata["ScenesToRegenerate"] = new List<int> { sceneNumber };
        if (feedback != null)
        {
            context.CustomPrompt = feedback;
        }
        
        return await ExecuteAsync(context, ct);
    }
}

/// <summary>
/// Result from video generation service.
/// </summary>
public class VideoGenerationResult
{
    public string VideoFilePath { get; set; } = string.Empty;
    public string? VideoUrl { get; set; }
    public double? DurationSeconds { get; set; }
    public string? Resolution { get; set; }
    public decimal? CostUsd { get; set; }
}
