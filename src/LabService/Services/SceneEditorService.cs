using System.Data;
using LabService.Data;
using LabService.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LabService.Services;

/// <summary>
/// Read-only view over the orchestrator's tables (<c>dbo.LanguageJobs</c>,
/// <c>dbo.LanguageJobOutputs</c>, <c>dbo.ScriptVersions</c>,
/// <c>dbo.TranslationVersions</c>) so the Video Edit Lab can present scenes
/// without a cross-service HTTP hop. Writes go ONLY to <c>lab.SceneEdits</c>.
/// </summary>
public interface ISceneEditorService
{
    Task<SceneListResponse?> GetScenesAsync(Guid jobId, string language, CancellationToken ct);

    Task<SceneEditEntity> UpdateSceneAsync(
        Guid jobId, string language, int sceneNumber,
        UpdateSceneRequest req, CancellationToken ct);

    Task<IReadOnlyList<SceneEditEntity>> GetEditHistoryAsync(
        Guid jobId, string language, CancellationToken ct);
}

public class SceneEditorService : ISceneEditorService
{
    private readonly LabDbContext _db;
    private readonly ILogger<SceneEditorService> _logger;

    public SceneEditorService(LabDbContext db, ILogger<SceneEditorService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<SceneListResponse?> GetScenesAsync(Guid jobId, string language, CancellationToken ct)
    {
        // Pull narration + scenesJson + duration via raw SQL against orchestrator tables.
        // We deliberately don't import OrchestratorService's EF models to keep the
        // microservice boundary clean.
        var conn = _db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open) await conn.OpenAsync(ct);

        string? narrationText = null;
        string? scenesJson    = null;
        double? voiceDuration = null;

        const string sql = @"
            SELECT TOP 1
                COALESCE(tv.TranslatedNarration, sv.NarrationText)          AS NarrationText,
                COALESCE(tv.TranslatedScenesJson, sv.ScenesJson)             AS ScenesJson,
                o.VoiceDurationSeconds                                       AS VoiceDurationSeconds
            FROM dbo.LanguageJobs lj
            LEFT JOIN dbo.LanguageJobOutputs o
                   ON o.LanguageJobId = lj.Id AND o.IsActive = 1
            LEFT JOIN dbo.ScriptVersions sv
                   ON sv.JobId = lj.JobId AND sv.IsActive = 1
            LEFT JOIN dbo.TranslationVersions tv
                   ON tv.LanguageJobId = lj.Id AND tv.IsActive = 1
            WHERE lj.JobId = @jobId
              AND lj.Language = @lang
            ORDER BY lj.CreatedAt DESC";

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = sql;
            cmd.Parameters.Add(new SqlParameter("@jobId", jobId));
            cmd.Parameters.Add(new SqlParameter("@lang", language));
            await using var rdr = await cmd.ExecuteReaderAsync(ct);
            if (await rdr.ReadAsync(ct))
            {
                narrationText = rdr["NarrationText"] as string;
                scenesJson    = rdr["ScenesJson"]    as string;
                voiceDuration = rdr["VoiceDurationSeconds"] is double d ? d : null;
            }
            else
            {
                return null;
            }
        }

        // Split narration into scenes — minimal re-implementation of
        // VideoStageExecutor.SplitNarrationIntoScenes so that the editor shows
        // the same 6-12 scene breakdown that the renderer used.
        var scenes = SplitNarration(narrationText ?? string.Empty);

        // Merge with scene edits (latest version wins).
        var edits = await _db.SceneEdits
            .Where(e => e.JobId == jobId && e.Language == language)
            .GroupBy(e => e.SceneNumber)
            .Select(g => g.OrderByDescending(x => x.Version).First())
            .ToListAsync(ct);
        var editsBy = edits.ToDictionary(e => e.SceneNumber);

        var sceneDtos = scenes.Select((seg, idx) =>
        {
            var n = idx + 1;
            var hasEdit = editsBy.TryGetValue(n, out var edit);
            var imgRel  = hasEdit ? edit!.ImageRelativePath : null;
            var narration = hasEdit && !string.IsNullOrWhiteSpace(edit!.NarrationText)
                ? edit!.NarrationText!
                : seg;
            return new SceneDto(
                SceneNumber:       n,
                NarrationSegment:  narration,
                ImageUrl:          imgRel != null ? $"/api/media/{imgRel}" : null,
                ImageRelativePath: imgRel,
                StartMs:           hasEdit ? edit!.StartMs : null,
                DurationMs:        hasEdit ? edit!.DurationMs : null,
                HasEdits:          hasEdit,
                Version:           hasEdit ? edit!.Version : 1
            );
        }).ToArray();

        return new SceneListResponse(jobId, language, voiceDuration, sceneDtos);
    }

    public async Task<SceneEditEntity> UpdateSceneAsync(
        Guid jobId, string language, int sceneNumber,
        UpdateSceneRequest req, CancellationToken ct)
    {
        var currentVersion = await _db.SceneEdits
            .Where(e => e.JobId == jobId && e.Language == language && e.SceneNumber == sceneNumber)
            .MaxAsync(e => (int?)e.Version, ct) ?? 0;

        var row = new SceneEditEntity
        {
            JobId             = jobId,
            Language          = language,
            SceneNumber       = sceneNumber,
            Version           = currentVersion + 1,
            NarrationText     = req.NarrationText,
            ImageRelativePath = req.ImageRelativePath,
            BgmRelativePath   = req.BgmRelativePath,
            StartMs           = req.StartMs,
            DurationMs        = req.DurationMs,
            ParamsJson        = req.ParamsJson,
            EditedBy          = req.EditedBy,
            IsApplied         = false
        };
        _db.SceneEdits.Add(row);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Scene edit saved. JobId={JobId}, Lang={Lang}, Scene={Scene}, Version={Ver}",
            jobId, language, sceneNumber, row.Version);
        return row;
    }

    public async Task<IReadOnlyList<SceneEditEntity>> GetEditHistoryAsync(
        Guid jobId, string language, CancellationToken ct)
    {
        return await _db.SceneEdits
            .Where(e => e.JobId == jobId && e.Language == language)
            .OrderBy(e => e.SceneNumber).ThenByDescending(e => e.Version)
            .ToListAsync(ct);
    }

    private static List<string> SplitNarration(string narration)
    {
        const int MinScenes = 6;
        const int MaxScenes = 12;

        var blocks = System.Text.RegularExpressions.Regex
            .Split(narration, @"\[SECTION_[^\]]*\]", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            .Select(b => b.Trim())
            .Where(b => b.Length > 20)
            .ToList();

        if (blocks.Count < MinScenes)
        {
            var sentences = System.Text.RegularExpressions.Regex
                .Split(narration, @"(?<=[\.\!\?।])\s+")
                .Select(s => s.Trim())
                .Where(s => s.Length > 10)
                .ToList();
            if (sentences.Count == 0) return new List<string>();
            var target = Math.Clamp(Math.Max(MinScenes, sentences.Count / 4), MinScenes, MaxScenes);
            var chunk = Math.Max(1, sentences.Count / target);
            blocks = new List<string>();
            for (int i = 0; i < sentences.Count; i += chunk)
            {
                var slice = sentences.Skip(i).Take(chunk);
                blocks.Add(string.Join(" ", slice));
                if (blocks.Count == target - 1)
                {
                    blocks.Add(string.Join(" ", sentences.Skip(i + chunk)));
                    break;
                }
            }
        }

        if (blocks.Count > MaxScenes)
        {
            var head = blocks.Take(MaxScenes - 1).ToList();
            head.Add(string.Join(" ", blocks.Skip(MaxScenes - 1)));
            blocks = head;
        }
        return blocks;
    }
}
