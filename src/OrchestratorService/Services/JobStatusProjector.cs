using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace OrchestratorService.Services;

/// <summary>
/// The missing bridge between the per-language <see cref="StageStatus"/> grid and the
/// job-level <see cref="PipelineJob.Status"/> / <see cref="PipelineJob.ContentStatus"/>
/// columns that drive the dashboard card and top-level progress circle.
/// </summary>
/// <remarks>
/// Called after every successful/failed stage transition inside
/// <c>PipelineOrchestratorCore</c>. See <c>docs/PIPELINE_RULES.md §8</c> for the full
/// roll-up table.
/// </remarks>
public interface IJobStatusProjector
{
    /// <summary>Recompute and persist <c>Job.Status</c> + <c>Job.ContentStatus</c> for a job.</summary>
    Task ProjectAsync(Guid jobId, CancellationToken ct = default);
}

public sealed class JobStatusProjector : IJobStatusProjector
{
    private readonly PipelineDbContext _db;
    private readonly ILogger<JobStatusProjector> _logger;

    public JobStatusProjector(PipelineDbContext db, ILogger<JobStatusProjector> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task ProjectAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) return;

        var langs = await _db.LanguageJobs
            .Where(l => l.JobId == jobId)
            .OrderBy(l => l.QueueOrder)
            .ToListAsync(ct);

        if (langs.Count == 0) return;

        var (newJobStatus, newContent) = Rollup(langs);

        if (job.Status != newJobStatus || job.ContentStatus != newContent)
        {
            _logger.LogInformation(
                "Job status projection: JobId={JobId} {OldJob}→{NewJob}, {OldContent}→{NewContent}",
                jobId, job.Status, newJobStatus, job.ContentStatus, newContent);

            job.Status        = newJobStatus;
            job.ContentStatus = newContent;
            job.UpdatedAt     = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    // ────────────────────────────────────────────────────────────────────────────
    // Roll-up rules — see docs/PIPELINE_RULES.md §8.1 for the full table.
    // Order matters: most-advanced condition wins, failure trumps everything.
    // ────────────────────────────────────────────────────────────────────────────
    private static (JobStatus jobStatus, ContentStatus contentStatus) Rollup(
        IReadOnlyList<SharedLibrary.Models.Database.LanguageJobEntity> langs)
    {
        // Hard-fail: any terminal failure on any language wins.
        if (langs.Any(l => IsHardFailed(l)))
            return (JobStatus.Failed, ContentStatus.Failed);

        // Primary is the first queued row.
        var primary = langs[0];

        bool Any(Func<SharedLibrary.Models.Database.LanguageJobEntity, bool> p) => langs.Any(p);
        bool All(Func<SharedLibrary.Models.Database.LanguageJobEntity, bool> p) => langs.All(p);
        static bool IsDone(StageStatus s)       => s == StageStatus.Completed || s == StageStatus.Skipped;
        static bool IsActive(StageStatus s)     => s == StageStatus.Processing || s == StageStatus.Retrying;
        static bool IsAwaiting(StageStatus s)   => s == StageStatus.AwaitingEdit;

        // ── Stage 6: Upload ────────────────────────────────────────────────────
        if (All(l => IsDone(l.UploadStatus)))
            return (JobStatus.Completed, ContentStatus.Published);
        if (Any(l => IsActive(l.UploadStatus)))
            return (JobStatus.Uploading, ContentStatus.Approved);

        // ── Stage 5: Review ────────────────────────────────────────────────────
        if (Any(l => IsAwaiting(l.ReviewStatus)))
            return (JobStatus.AwaitingApproval, ContentStatus.InReview);
        if (All(l => IsDone(l.ReviewStatus)))
            return (JobStatus.Approved, ContentStatus.Approved);
        if (Any(l => IsActive(l.ReviewStatus)))
            return (JobStatus.AwaitingApproval, ContentStatus.InReview);

        // ── Stage 4: Video ─────────────────────────────────────────────────────
        if (All(l => IsDone(l.VideoStatus)))
            return (JobStatus.VideoReady, ContentStatus.VideosRendered);
        if (Any(l => IsActive(l.VideoStatus)))
            return (JobStatus.GeneratingVideo, ContentStatus.NarrationGenerated);

        // ── Stage 3: Voice ─────────────────────────────────────────────────────
        if (All(l => IsDone(l.VoiceStatus)))
            return (JobStatus.VoiceReady, ContentStatus.NarrationGenerated);
        if (Any(l => IsActive(l.VoiceStatus)))
            return (JobStatus.GeneratingVoice, ContentStatus.TranslationComplete);

        // ── Stage 2: Translation ───────────────────────────────────────────────
        if (All(l => IsDone(l.TranslationStatus)))
            return (JobStatus.TranslationReady, ContentStatus.TranslationComplete);
        if (Any(l => IsActive(l.TranslationStatus)))
            return (JobStatus.Translating, ContentStatus.ScriptGenerated);

        // ── Stage 1: Script ────────────────────────────────────────────────────
        if (IsAwaiting(primary.ScriptStatus))
            return (JobStatus.AwaitingApproval, ContentStatus.ScriptGenerated);
        if (IsDone(primary.ScriptStatus))
            return (JobStatus.ScriptReady, ContentStatus.ScriptGenerated);
        if (IsActive(primary.ScriptStatus))
            return (JobStatus.GeneratingScript, ContentStatus.Draft);

        return (JobStatus.Pending, ContentStatus.Draft);
    }

    private static bool IsHardFailed(SharedLibrary.Models.Database.LanguageJobEntity l) =>
        l.ScriptStatus       == StageStatus.Failed ||
        l.TranslationStatus  == StageStatus.Failed ||
        l.VoiceStatus        == StageStatus.Failed ||
        l.VideoStatus        == StageStatus.Failed ||
        l.ReviewStatus       == StageStatus.Failed ||
        l.UploadStatus       == StageStatus.Failed;
}
