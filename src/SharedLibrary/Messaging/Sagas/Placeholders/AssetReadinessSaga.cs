using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Messaging.Sagas;

namespace SharedLibrary.Messaging.Sagas.Placeholders;

// =============================================================================
//  RELI.7 placeholder — AssetReadinessSaga
//
//  ⚠️  This file is provisional.  At Phase 2 milestone **AI.0** it relocates to
//      `src/AssetIntelligenceService/Sagas/AssetReadinessSaga.cs` (its true
//      bounded-context owner per ADR-0001).  Until then this stub lives in
//      SharedLibrary so the saga primitives compile and the contract is
//      reviewable.
//
//  Lifecycle (locked by ADR-0003):
//      ScriptLocked → AssetPlanned → AssetGenerated[*] → AssetReady
//      Render is gated on AssetReady.  Generation never blocks the pipeline.
// =============================================================================

public sealed class AssetReadinessState
{
    public Guid JobId { get; set; }
    public bool ScriptLocked { get; set; }
    public bool AssetPlanned { get; set; }
    public List<Guid> PendingAssetIds { get; set; } = new();
    public List<Guid> ReadyAssetIds { get; set; } = new();
    public bool AssetReadyEmitted { get; set; }
}

/// <summary>
/// PLACEHOLDER — see file header.  Concrete implementation lands at AI.0.
/// </summary>
public sealed class AssetReadinessSaga : ISaga<AssetReadinessState>
{
    public string SagaType => "AssetReadiness";

    public Task<SagaStepResult<AssetReadinessState>> StepAsync(
        AssetReadinessState current, object trigger, CancellationToken ct)
    {
        // Real wiring happens at AI.0.  For now: no-op transition.
        return Task.FromResult(new SagaStepResult<AssetReadinessState>(
            current, Array.Empty<OutboxMessage>()));
    }
}
