using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;

namespace IntelligenceService.Services;

/// <summary>BNOS Commit 14 — single-writer repository over <c>intel.AudienceTraces</c>.</summary>
public interface IAudienceTraceRepository
{
    Task<AudienceTraceEntity> AppendAsync(AudienceTraceEntity entity, CancellationToken ct = default);
    Task<int> AppendBatchAsync(IReadOnlyList<AudienceTraceEntity> entities, CancellationToken ct = default);
    Task<IReadOnlyList<AudienceTraceEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default);
    Task<IReadOnlyList<AudienceTraceEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default);
}
