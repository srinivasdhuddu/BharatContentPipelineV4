using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data.Entities;
using SharedLibrary.Narrative.Script;

namespace IntelligenceService.Services;

/// <summary>
/// BNOS — single-writer repository over <c>intel.NarrativePlans</c> + the
/// scene/beat/edge/node child tables. Owned exclusively by IntelligenceService
/// (ADR-0010). All other services read this through the HTTP API in Commit 7.
/// </summary>
public interface INarrativePlanRepository
{
    /// <summary>
    /// Inserts (or updates by id) a plan and all of its scenes, beats, nodes, edges.
    /// Returns the persisted root entity.
    /// </summary>
    Task<NarrativePlanEntity> UpsertAsync(NarrativePlan plan, CancellationToken ct = default);

    /// <summary>Loads the plan root by id, or null if it does not exist.</summary>
    Task<NarrativePlanEntity?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Returns all scenes for the given plan ordered by <c>OrderInPlan</c>.</summary>
    Task<IReadOnlyList<ScriptSceneEntity>> GetScenesAsync(Guid planId, CancellationToken ct = default);

    /// <summary>Returns all beats for the given plan, ordered by scene then beat order.</summary>
    Task<IReadOnlyList<BeatEntity>> GetBeatsAsync(Guid planId, CancellationToken ct = default);
}
