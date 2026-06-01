// VL.cog.shortcircuit.copy.fs — Filesystem implementation of IRenderArtifactCopier.
//
// Production strategy:
//   • Source job's active LanguageJobOutput rows expose VideoFilePath
//     (local disk path) and VideoUrl (e.g. /api/media/render/{file}.mp4).
//   • For every (source.Language → target.Language) pair we find under
//     the same parent jobId, we copy the source MP4 to a target-keyed
//     path and stamp the target's active output row with the new path
//     + a regenerated public URL (same /api/media/render/ prefix).
//   • Languages that exist in source but not target are skipped (no
//     LanguageJob to attach them to). Languages that exist in target
//     but not source remain untouched (would re-render normally if
//     short-circuit weren't approved — but caller already chose to
//     skip; the missing-language scenes will look broken until a
//     follow-on patch handles partial-coverage cache hits).
//
// Failure modes (each logs warning, contributes to AnyArtifactsCopied
// flag — caller decides whether to abort the short-circuit):
//   • Source LanguageJobOutput has null/empty VideoFilePath
//   • Source file does not exist on disk
//   • Target LanguageJob does not exist for the source's Language
//   • Target has no active LanguageJobOutput row
//   • File.Copy throws (permissions / disk full / etc.)
//
// IMPORTANT: This impl assumes source + target services share the same
// filesystem mount (the standard docker-compose deployment). Future
// object-storage swap is a single-file patch — interface stays.

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrchestratorService.Data;

namespace OrchestratorService.Services;

public sealed class FilesystemRenderArtifactCopier : IRenderArtifactCopier
{
    private readonly PipelineDbContext _db;
    private readonly ILogger<FilesystemRenderArtifactCopier> _logger;

    public FilesystemRenderArtifactCopier(
        PipelineDbContext db,
        ILogger<FilesystemRenderArtifactCopier> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<RenderArtifactCopyResult> CopyAsync(
        Guid sourceJobId,
        Guid targetJobId,
        CancellationToken ct = default)
    {
        if (sourceJobId == Guid.Empty)
            throw new ArgumentException("sourceJobId required.", nameof(sourceJobId));
        if (targetJobId == Guid.Empty)
            throw new ArgumentException("targetJobId required.", nameof(targetJobId));
        if (sourceJobId == targetJobId)
            throw new ArgumentException("sourceJobId and targetJobId must differ — refusing self-copy.", nameof(targetJobId));

        // 1. Pull every source LanguageJob along with its active output.
        var sourceLangs = await _db.LanguageJobs
            .Where(l => l.JobId == sourceJobId)
            .ToListAsync(ct);

        if (sourceLangs.Count == 0)
        {
            _logger.LogWarning(
                "Render-artifact copy: source JobId={SourceJobId} has no LanguageJobs — nothing to copy.",
                sourceJobId);
            return RenderArtifactCopyResult.Empty;
        }

        var sourceLangIds = sourceLangs.Select(l => l.Id).ToHashSet();
        var sourceOutputs = await _db.LanguageJobOutputs
            .Where(o => sourceLangIds.Contains(o.LanguageJobId) && o.IsActive)
            .ToListAsync(ct);

        // 2. Pull every target LanguageJob along with its active output.
        var targetLangs = await _db.LanguageJobs
            .Where(l => l.JobId == targetJobId)
            .ToListAsync(ct);

        if (targetLangs.Count == 0)
        {
            _logger.LogWarning(
                "Render-artifact copy: target JobId={TargetJobId} has no LanguageJobs — cannot attach copied artifacts.",
                targetJobId);
            return RenderArtifactCopyResult.Empty;
        }

        var targetLangIds = targetLangs.Select(l => l.Id).ToHashSet();
        var targetOutputs = await _db.LanguageJobOutputs
            .Where(o => targetLangIds.Contains(o.LanguageJobId) && o.IsActive)
            .ToListAsync(ct);

        // 3. Walk source by language; resolve target by same language.
        var copied = 0;
        long totalBytes = 0;

        foreach (var sourceLang in sourceLangs)
        {
            var sourceOutput = sourceOutputs.FirstOrDefault(o => o.LanguageJobId == sourceLang.Id);
            if (sourceOutput is null
                || string.IsNullOrWhiteSpace(sourceOutput.VideoFilePath))
            {
                _logger.LogDebug(
                    "Render-artifact copy: skipped Language={Lang} (no active output / no video path).",
                    sourceLang.Language);
                continue;
            }

            if (!File.Exists(sourceOutput.VideoFilePath))
            {
                _logger.LogWarning(
                    "Render-artifact copy: source file missing for Language={Lang}, Path={Path}",
                    sourceLang.Language, sourceOutput.VideoFilePath);
                continue;
            }

            var targetLang = targetLangs.FirstOrDefault(l => l.Language == sourceLang.Language);
            if (targetLang is null)
            {
                _logger.LogDebug(
                    "Render-artifact copy: target has no LanguageJob for Language={Lang} — skipping.",
                    sourceLang.Language);
                continue;
            }

            var targetOutput = targetOutputs.FirstOrDefault(o => o.LanguageJobId == targetLang.Id);
            if (targetOutput is null)
            {
                _logger.LogWarning(
                    "Render-artifact copy: target LanguageJob {LangId} has no active LanguageJobOutput row — skipping.",
                    targetLang.Id);
                continue;
            }

            var sourceDir = Path.GetDirectoryName(sourceOutput.VideoFilePath) ?? string.Empty;
            var sourceExt = Path.GetExtension(sourceOutput.VideoFilePath);
            var targetFileName = $"{targetJobId}_{sourceLang.Language}{sourceExt}";
            var targetFilePath = string.IsNullOrEmpty(sourceDir)
                ? targetFileName
                : Path.Combine(sourceDir, targetFileName);

            try
            {
                File.Copy(sourceOutput.VideoFilePath, targetFilePath, overwrite: true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Render-artifact copy: File.Copy failed Language={Lang}, From={From}, To={To}",
                    sourceLang.Language, sourceOutput.VideoFilePath, targetFilePath);
                continue;
            }

            long bytes = 0;
            try { bytes = new FileInfo(targetFilePath).Length; }
            catch { /* best-effort metric */ }

            targetOutput.VideoFilePath        = targetFilePath;
            targetOutput.VideoUrl             = BuildVideoUrl(targetFilePath);
            targetOutput.VideoDurationSeconds = sourceOutput.VideoDurationSeconds;
            targetOutput.VideoResolution      = sourceOutput.VideoResolution;
            targetOutput.VideoFileSizeBytes   = sourceOutput.VideoFileSizeBytes ?? bytes;
            targetOutput.UpdatedAt            = DateTime.UtcNow;

            copied++;
            totalBytes += bytes;
        }

        if (copied > 0)
        {
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Render-artifact copy: {Count} language(s) copied, {Bytes} bytes total. Source={Source} → Target={Target}",
                copied, totalBytes, sourceJobId, targetJobId);
        }

        // Innovation 4.5d — coverage gate. We compare against the TARGET
        // language count: if any target language did NOT end up with a
        // copied MP4, the short-circuit is unsafe (Job would flip to
        // VideoReady with one LanguageJob output still null).
        var languagesMissing = targetLangs.Count - copied;
        if (languagesMissing < 0) languagesMissing = 0; // defensive
        var isCompleteCoverage = copied > 0 && languagesMissing == 0;

        if (!isCompleteCoverage && copied > 0)
        {
            _logger.LogWarning(
                "Render-artifact copy: PARTIAL COVERAGE — {Copied}/{Target} target language(s) received an artifact. Source={Source} → Target={TargetJob}. The executor will treat this as a copy failure and refuse to short-circuit.",
                copied, targetLangs.Count, sourceJobId, targetJobId);
        }

        return new RenderArtifactCopyResult(
            LanguagesCopied:      copied,
            TotalBytesCopied:     totalBytes,
            AnyArtifactsCopied:   copied > 0,
            LanguagesMissing:     languagesMissing,
            IsCompleteCoverage:   isCompleteCoverage);
    }

    private static string BuildVideoUrl(string outputPath)
    {
        var fileName = Path.GetFileName(outputPath);
        return string.IsNullOrWhiteSpace(fileName) ? string.Empty : $"/api/media/render/{fileName}";
    }
}
