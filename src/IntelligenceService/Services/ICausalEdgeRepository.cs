using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;

namespace IntelligenceService.Services;

/// <summary>BNOS Commit 16b — single-writer repository over <c>intel.CausalEdges</c>.</summary>
public interface ICausalEdgeRepository
{
    Task<CausalEdgeEntity> AppendAsync(CausalEdgeEntity entity, CancellationToken ct = default);
    Task<int> AppendBatchAsync(IReadOnlyList<CausalEdgeEntity> entities, CancellationToken ct = default);
    Task<IReadOnlyList<CausalEdgeEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default);
    Task<IReadOnlyList<CausalEdgeEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default);
}
