using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;

namespace IntelligenceService.Services;

/// <summary>BNOS Commit 15 — single-writer repository over <c>intel.MemoryThreads</c>.</summary>
public interface IMemoryThreadRepository
{
    Task<MemoryThreadEntity> AppendAsync(MemoryThreadEntity entity, CancellationToken ct = default);
    Task<int> AppendBatchAsync(IReadOnlyList<MemoryThreadEntity> entities, CancellationToken ct = default);
    Task<IReadOnlyList<MemoryThreadEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default);
    Task<IReadOnlyList<MemoryThreadEntity>> GetByJobAsync(Guid jobId, CancellationToken ct = default);
}
