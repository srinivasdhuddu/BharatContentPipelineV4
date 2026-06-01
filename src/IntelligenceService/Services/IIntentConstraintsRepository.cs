using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;

namespace IntelligenceService.Services;

/// <summary>
/// BNOS Commit 13 — single-writer repository over <c>intel.IntentConstraints</c>.
/// </summary>
public interface IIntentConstraintsRepository
{
    Task<IntentConstraintsEntity> AppendAsync(IntentConstraintsEntity entity, CancellationToken ct = default);
    Task<IReadOnlyList<IntentConstraintsEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default);
    Task<IntentConstraintsEntity?> GetLatestByPlanAsync(Guid narrativePlanId, CancellationToken ct = default);
}
