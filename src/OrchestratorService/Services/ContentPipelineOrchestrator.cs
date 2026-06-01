using Hangfire;
using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Stages;
using SharedLibrary.Constants;
using SharedLibrary.DTOs;
using SharedLibrary.Enums;
using SharedLibrary.Events;
using SharedLibrary.Interfaces;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;

namespace OrchestratorService.Services;

public class ContentPipelineOrchestrator : IPipelineOrchestrator
{
    private readonly PipelineDbContext    _db;
    private readonly PipelineHttpClients  _clients;
    private readonly IBackgroundJobClient _hangfire;
    private readonly IJobEventStore       _events;
    private readonly ILogger<ContentPipelineOrchestrator> _logger;
    private readonly CinemaOsSubdomainRunner _cinemaOsRunner;

    public ContentPipelineOrchestrator(PipelineDbContext db, PipelineHttpClients clients,
        IBackgroundJobClient hangfire, IJobEventStore events,
        ILogger<ContentPipelineOrchestrator> logger,
        CinemaOsSubdomainRunner cinemaOsRunner)
    {
        _db             = db;
        _clients        = clients;
        _hangfire       = hangfire;
        _events         = events;
        _logger         = logger;
        _cinemaOsRunner = cinemaOsRunner;
    }

    // ── Public API ────────────────────────────────────────────────────────────

    public async Task<Guid> StartJobAsync(CreateJobRequest request, CancellationToken ct = default)
    {
        var job = new PipelineJob
        {
            Topic       = request.Topic,
            Niche       = request.Niche,
            ToneStyle   = request.ToneStyle,
            Status      = JobStatus.Pending,
            // V3.1: normalize so WorldSim/CharacterAnimated implicitly enable Parallax2_5D.
            RenderModes = request.RenderModes.Normalize()
        };

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);

        // V3.1: append the first domain event. Slideshow jobs still run unchanged
        // through existing stage executors; the event log is plumbing for now.
        await _events.AppendAsync(
            job.Id,
            JobEventTypes.JobCreated,
            payloadJson: System.Text.Json.JsonSerializer.Serialize(new
            {
                job.Topic,
                Niche       = job.Niche.ToString(),
                RenderModes = job.RenderModes.ToString()
            }),
            ct: ct);

        _logger.LogInformation("Job created. Id={JobId} Topic={Topic} RenderModes={Modes}",
            job.Id, job.Topic, job.RenderModes);

        // RCOS-INFRA-2: invoke all 10 CinemaOS subdomains once per real job.
        // Best-effort — a probe/bus failure logs a warning but never fails job
        // creation. Seed is derived deterministically from the job GUID so
        // re-creating an identical job replays identical receipts.
        try
        {
            long seed = unchecked((long)((ulong)job.Id.GetHashCode() & 0x7FFFFFFFUL));
            int published = await _cinemaOsRunner.RunAsync(job.Id.ToString("D"), seed, ct);
            _logger.LogInformation(
                "cinema.rcos.infra2 ran {Published} subdomain receipts. JobId={JobId}",
                published, job.Id);
        }
        catch (Exception cinemaEx)
        {
            _logger.LogWarning(cinemaEx,
                "cinema.rcos.infra2 runner threw (non-fatal). JobId={JobId}", job.Id);
        }

        // Enqueue background pipeline execution
        _hangfire.Enqueue<IPipelineOrchestrator>(o => o.RunPipelineAsync(job.Id, CancellationToken.None));

        return job.Id;
    }

    public async Task<JobStatusResponse?> GetStatusAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs
            .Include(j => j.Script)
            .Include(j => j.LanguageVariants)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);

        if (job is null) return null;

        // Fetch from LanguageJobs table (new pipeline model) which has actual stage statuses
        var languageJobs = await _db.LanguageJobs
            .Where(lj => lj.JobId == jobId)
            .ToListAsync(ct);

        return MapToResponse(job, languageJobs);
    }

    public async Task<List<JobStatusResponse>> ListJobsAsync(int page = 1, int pageSize = 20,
        CancellationToken ct = default)
    {
        var jobs = await _db.Jobs
            .Include(j => j.LanguageVariants)
            .OrderByDescending(j => j.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        // Fetch all language jobs for these jobs
        var jobIds = jobs.Select(j => j.Id).ToList();
        var languageJobs = await _db.LanguageJobs
            .Where(lj => jobIds.Contains(lj.JobId))
            .ToListAsync(ct);

        return jobs.Select(j => MapToResponse(j, languageJobs.Where(lj => lj.JobId == j.Id).ToList())).ToList();
    }

    public async Task ApproveAsync(Guid jobId, ApprovalRequest request, CancellationToken ct = default)
    {
        var job = await _db.Jobs
            .Include(j => j.LanguageVariants)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct)
            ?? throw new KeyNotFoundException($"Job {jobId} not found.");

        if (job.Status != JobStatus.AwaitingApproval)
            throw new InvalidOperationException($"Job {jobId} is not awaiting approval (status: {job.Status}).");

        var targetVariants = request.Languages is { Count: > 0 }
            ? job.LanguageVariants.Where(v => request.Languages.Contains(v.Language)).ToList()
            : job.LanguageVariants;

        foreach (var variant in targetVariants)
        {
            variant.Status    = request.Approved ? LanguageVariantStatus.Approved : LanguageVariantStatus.Rejected;
            variant.UpdatedAt = DateTime.UtcNow;
            if (!request.Approved && request.RejectionNote is not null)
                variant.ErrorMessage = request.RejectionNote;
        }

        job.Status    = request.Approved ? JobStatus.Approved : JobStatus.Rejected;
        job.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        if (request.Approved)
        {
            _hangfire.Enqueue<IPipelineOrchestrator>(
                o => o.UploadApprovedVariantsAsync(jobId, CancellationToken.None));
        }

        _logger.LogInformation("Job {JobId} {Action}.", jobId, request.Approved ? "approved" : "rejected");
    }

    // ── Background pipeline stages ────────────────────────────────────────────

    [AutomaticRetry(Attempts = 2)]
    public async Task RunPipelineAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct)
            ?? throw new KeyNotFoundException($"Job {jobId} not found.");

        try
        {
            // Stage 1 — Generate script
            await UpdateJobStatusAsync(job, JobStatus.GeneratingScript, ct);
            // Legacy path: primary language not stored on PipelineJob, so default to the
            // first LanguageJob's language (or English). The stage-executor path
            // (ScriptStageExecutor) sends the real per-language selection via context.Language.
            var firstLang = await _db.LanguageJobs
                .Where(lj => lj.JobId == jobId)
                .OrderBy(lj => lj.QueueOrder)
                .Select(lj => (Language?)lj.Language)
                .FirstOrDefaultAsync(ct) ?? Language.English;
            var script = await _clients.GenerateScriptAsync(
                new CreateJobRequest
                {
                    Topic = job.Topic,
                    Niche = job.Niche,
                    ToneStyle = job.ToneStyle,
                    DurationMinutes = job.DurationMinutes > 0 ? job.DurationMinutes : 6,
                    PrimaryLanguage = firstLang
                },
                jobId, ct);

            _db.Scripts.Add(script);
            await _db.SaveChangesAsync(ct);
            await UpdateJobStatusAsync(job, JobStatus.ScriptReady, ct);

            // Stage 2 — Translate to all 11 languages
            await UpdateJobStatusAsync(job, JobStatus.Translating, ct);
            var variants = await _clients.TranslateAllAsync(script, ct);

            _db.Variants.AddRange(variants);
            await _db.SaveChangesAsync(ct);
            await UpdateJobStatusAsync(job, JobStatus.TranslationReady, ct);

            // Stage 3 — Generate voice + video per language (parallel)
            await UpdateJobStatusAsync(job, JobStatus.GeneratingVoice, ct);
            await Task.WhenAll(variants.Select(v => GenerateMediaForVariantAsync(v, ct)));

            await _db.SaveChangesAsync(ct);
            await UpdateJobStatusAsync(job, JobStatus.AwaitingApproval, ct);

            _logger.LogInformation("Job {JobId} is ready for approval.", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pipeline failed for job {JobId}", jobId);
            job.Status       = JobStatus.Failed;
            job.ErrorMessage = ex.Message;
            job.UpdatedAt    = DateTime.UtcNow;
            await _db.SaveChangesAsync(CancellationToken.None);
        }
    }

    [AutomaticRetry(Attempts = 2)]
    public async Task UploadApprovedVariantsAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs
            .Include(j => j.LanguageVariants)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct)
            ?? throw new KeyNotFoundException($"Job {jobId} not found.");

        await UpdateJobStatusAsync(job, JobStatus.Uploading, ct);

        var approved = job.LanguageVariants
            .Where(v => v.Status == LanguageVariantStatus.Approved)
            .ToList();

        var uploadTasks = approved.Select(async v =>
        {
            try
            {
                v.Status    = LanguageVariantStatus.Uploading;
                v.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);

                var videoId = await _clients.UploadToYouTubeAsync(v, ct);
                v.YouTubeVideoId = videoId;
                v.Status         = LanguageVariantStatus.Uploaded;
                v.UpdatedAt      = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Upload failed for {Language}", v.Language);
                v.Status       = LanguageVariantStatus.Failed;
                v.ErrorMessage = ex.Message;
                v.UpdatedAt    = DateTime.UtcNow;
                await _db.SaveChangesAsync(CancellationToken.None);
            }
        });

        await Task.WhenAll(uploadTasks);

        var allDone = job.LanguageVariants.All(v =>
            v.Status is LanguageVariantStatus.Uploaded or LanguageVariantStatus.Rejected
                     or LanguageVariantStatus.Failed);

        if (allDone)
        {
            job.Status    = JobStatus.Completed;
            job.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        _logger.LogInformation("Upload complete for job {JobId}.", jobId);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task GenerateMediaForVariantAsync(LanguageVariant variant, CancellationToken ct)
    {
        try
        {
            variant.Status    = LanguageVariantStatus.VoiceGenerating;
            variant.UpdatedAt = DateTime.UtcNow;

            var audioPath = await _clients.SynthesiseVoiceAsync(variant, ct);
            variant.AudioFilePath = audioPath;

            // X3.0: VideoService was removed (CL.1). The legacy fast-path no longer
            // generates video — that responsibility moved to the stage-executor pipeline
            // (VideoStageExecutor → CinematicRenderService). Mark this legacy variant
            // as failed-with-note so any caller still on this path sees a loud error
            // instead of a silent skip. New jobs MUST go through the stage pipeline.
            _ = ct;
            variant.Status       = LanguageVariantStatus.Failed;
            variant.ErrorMessage = "Legacy ContentPipelineOrchestrator no longer renders video. " +
                                   "Use the stage-executor pipeline (VideoStageExecutor / " +
                                   "CinematicRenderService) — see ADR-0002 / X3.0.";
            variant.UpdatedAt    = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media generation failed for {Language}", variant.Language);
            variant.Status       = LanguageVariantStatus.Failed;
            variant.ErrorMessage = ex.Message;
            variant.UpdatedAt    = DateTime.UtcNow;
        }
    }

    private async Task UpdateJobStatusAsync(PipelineJob job, JobStatus status, CancellationToken ct)
    {
        job.Status    = status;
        job.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    private static JobStatusResponse MapToResponse(PipelineJob job, List<LanguageJobEntity> languageJobs)
    {
        // If we have language jobs from the new pipeline, use those
        // Otherwise fall back to LanguageVariants (legacy)
        var variants = languageJobs.Count > 0
            ? languageJobs.Select(lj => new VariantStatus
            {
                Language = lj.Language,
                StatusName = DetermineOverallStatus(lj),
                YouTubeUrl = null, // Would need to be stored in LanguageJobOutput
                VideoFilePath = null, // Would need to look up from LanguageJobOutput
                Error = lj.LastErrorMessage,
                // Include individual stage statuses for the UI
                ScriptStatus = lj.ScriptStatus,
                TranslationStatus = lj.TranslationStatus,
                VoiceStatus = lj.VoiceStatus,
                VideoStatus = lj.VideoStatus,
                ReviewStatus = lj.ReviewStatus,
                UploadStatus = lj.UploadStatus
            }).ToList()
            : job.LanguageVariants.Select(v => new VariantStatus
            {
                Language = v.Language,
                StatusName = v.Status.ToString(),
                YouTubeUrl = v.YouTubeUrl,
                VideoFilePath = v.VideoFilePath,
                Error = v.ErrorMessage
            }).ToList();

        // Determine primary language from language jobs (the one with ScriptStatus != Skipped)
        var primaryLang = languageJobs.FirstOrDefault(lj => lj.ScriptStatus != StageStatus.Skipped)?.Language;

        return new JobStatusResponse
        {
            JobId = job.Id,
            Topic = job.Topic,
            Niche = job.Niche,
            Status = job.Status,
            Error = job.ErrorMessage,
            Created = job.CreatedAt,
            Updated = job.UpdatedAt,
            PrimaryLanguage = primaryLang,
            Variants = variants
        };
    }

    private static string DetermineOverallStatus(LanguageJobEntity lj)
    {
        // Determine the current stage name based on stage statuses
        if (lj.UploadStatus == StageStatus.Completed) return "Uploaded";
        if (lj.UploadStatus == StageStatus.Processing) return "Uploading";
        if (lj.ReviewStatus == StageStatus.Completed) return "Approved";
        if (lj.ReviewStatus == StageStatus.Processing || lj.ReviewStatus == StageStatus.AwaitingEdit) return "AwaitingReview";
        if (lj.VideoStatus == StageStatus.Completed) return "VideoReady";
        if (lj.VideoStatus == StageStatus.Processing) return "GeneratingVideo";
        if (lj.VoiceStatus == StageStatus.Completed || lj.VoiceStatus == StageStatus.Skipped) return "VoiceReady";
        if (lj.VoiceStatus == StageStatus.Processing) return "GeneratingVoice";
        if (lj.TranslationStatus == StageStatus.Completed || lj.TranslationStatus == StageStatus.Skipped) return "TranslationReady";
        if (lj.TranslationStatus == StageStatus.Processing) return "Translating";
        if (lj.ScriptStatus == StageStatus.Completed || lj.ScriptStatus == StageStatus.Skipped) return "ScriptReady";
        if (lj.ScriptStatus == StageStatus.Processing) return "GeneratingScript";
        
        // Check for failures
        if (lj.VideoStatus == StageStatus.Failed) return "Failed";
        if (lj.VoiceStatus == StageStatus.Failed) return "Failed";
        if (lj.TranslationStatus == StageStatus.Failed) return "Failed";
        if (lj.ScriptStatus == StageStatus.Failed) return "Failed";
        
        return "Pending";
    }
}
