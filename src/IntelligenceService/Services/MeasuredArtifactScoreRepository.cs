using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelligenceService.Services;

/// <summary>EF Core implementation of <see cref="IMeasuredArtifactScoreRepository"/>.</summary>
public sealed class MeasuredArtifactScoreRepository : IMeasuredArtifactScoreRepository
{
    private readonly IntelDbContext _db;

    public MeasuredArtifactScoreRepository(IntelDbContext db) => _db = db;

    public async Task<MeasuredArtifactScoreEntity> AppendAsync(MeasuredArtifactScoreEntity score, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(score);
        Validate(score);

        if (score.Id == Guid.Empty) score.Id = Guid.NewGuid();
        if (score.MeasuredAt == default) score.MeasuredAt = DateTime.UtcNow;
        score.DiagnosticsJson ??= "{}";

        _db.MeasuredArtifactScores.Add(score);
        await _db.SaveChangesAsync(ct);
        return score;
    }

    public async Task<int> AppendBatchAsync(IReadOnlyList<MeasuredArtifactScoreEntity> scores, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(scores);
        if (scores.Count == 0) return 0;

        var now = DateTime.UtcNow;
        foreach (var s in scores)
        {
            ArgumentNullException.ThrowIfNull(s);
            Validate(s);
            if (s.Id == Guid.Empty) s.Id = Guid.NewGuid();
            if (s.MeasuredAt == default) s.MeasuredAt = now;
            s.DiagnosticsJson ??= "{}";
        }

        _db.MeasuredArtifactScores.AddRange(scores);
        return await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<MeasuredArtifactScoreEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default)
    {
        return await _db.MeasuredArtifactScores
            .AsNoTracking()
            .Where(s => s.JobId == jobId)
            .OrderBy(s => s.MeasuredAt).ThenBy(s => s.ScorerName)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MeasuredArtifactScoreEntity>> GetLatestByArtifactAsync(Guid jobId, string artifactKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(artifactKey))
            throw new ArgumentException("artifactKey is required.", nameof(artifactKey));

        var rows = await _db.MeasuredArtifactScores
            .AsNoTracking()
            .Where(s => s.JobId == jobId && s.ArtifactKey == artifactKey)
            .ToListAsync(ct);

        return rows
            .GroupBy(s => s.ScorerName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(s => s.MeasuredAt).First())
            .OrderBy(s => s.ScorerName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void Validate(MeasuredArtifactScoreEntity s)
    {
        if (string.IsNullOrWhiteSpace(s.ArtifactKey))
            throw new ArgumentException("ArtifactKey is required.", nameof(s));
        if (string.IsNullOrWhiteSpace(s.ScorerName))
            throw new ArgumentException("ScorerName is required.", nameof(s));
        if (double.IsNaN(s.Score) || s.Score < 0d || s.Score > 1d)
            throw new ArgumentOutOfRangeException(nameof(s), s.Score, "Score must lie in [0, 1].");
    }
}
