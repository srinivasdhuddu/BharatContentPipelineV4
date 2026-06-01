using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;

namespace IntelligenceService.Services;

/// <summary>
/// BNOS Commit 8c — single-writer repository for <c>intel.NarrativeMutations</c>.
/// NarrativeService's self-correction loop funnels every applied mutation
/// through here per ADR-0010.
/// </summary>
public interface INarrativeMutationRepository
{
    /// <summary>Append a mutation audit row.</summary>
    Task<NarrativeMutationEntity> AppendAsync(NarrativeMutationEntity entry, CancellationToken ct = default);

    /// <summary>All mutation rows for a plan, ordered by iteration / time.</summary>
    Task<IReadOnlyList<NarrativeMutationEntity>> GetByPlanAsync(Guid narrativePlanId, CancellationToken ct = default);
}
