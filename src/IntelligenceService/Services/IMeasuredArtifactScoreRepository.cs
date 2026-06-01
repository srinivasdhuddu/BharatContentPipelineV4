using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;

namespace IntelligenceService.Services;

/// <summary>
/// BNOS — single-writer repository for <c>intel.MeasuredArtifactScores</c> (Commit 8b).
/// All ValidationService scorers funnel through here per ADR-0010.
/// </summary>
public interface IMeasuredArtifactScoreRepository
{
    /// <summary>Append a single objective score row. Always inserts (no update semantics).</summary>
    Task<MeasuredArtifactScoreEntity> AppendAsync(MeasuredArtifactScoreEntity score, CancellationToken ct = default);

    /// <summary>Append a batch transactionally (all-or-nothing).</summary>
    Task<int> AppendBatchAsync(IReadOnlyList<MeasuredArtifactScoreEntity> scores, CancellationToken ct = default);

    /// <summary>All scores for a given job.</summary>
    Task<IReadOnlyList<MeasuredArtifactScoreEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Latest score (per scorer) for a given artifact key under a job.</summary>
    Task<IReadOnlyList<MeasuredArtifactScoreEntity>> GetLatestByArtifactAsync(Guid jobId, string artifactKey, CancellationToken ct = default);
}
