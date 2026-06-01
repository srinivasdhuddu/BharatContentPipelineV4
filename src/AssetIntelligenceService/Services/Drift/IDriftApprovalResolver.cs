// ALS2-4 — Drift approval resolver.
//
// Tiny query/mutate surface for the DriftApprovalPump.  Lives here (not in
// SharedLibrary) because it is an AssetIntelligenceService-internal admin
// concern: the pump and its EF-bound resolver are the only callers.
//
// Reason-trace namespace: asset.drift.resolver.

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.Assets.V2.Drift;

namespace AssetIntelligenceService.Services.Drift;

/// <summary>
/// Read + write surface restricted to the "approved-but-not-yet-resolved"
/// proposal lifecycle slice.  Production binds <see cref="EfDriftApprovalResolver"/>
/// over <c>ai.AssetGenerationProposals</c>; tests pass a fake.
/// </summary>
public interface IDriftApprovalResolver
{
    /// <summary>
    /// Snapshot of proposals where <c>OperatorVerdict = Approved</c> AND
    /// <c>ResolvedAssetId IS NULL</c>, ordered deterministically by
    /// <c>ProposedUtc ASC, Id ASC</c>.
    /// </summary>
    IReadOnlyList<AssetGenerationProposal> ApprovedAndUnresolved();

    /// <summary>
    /// Stamp <c>ResolvedAssetId</c> once a downstream factory completion
    /// signal lands.  Idempotent for the same (proposalId, assetId) pair.
    /// Throws if the proposal does not exist or is not in <c>Approved</c>
    /// state — no silent stamping of pending/rejected rows.
    /// </summary>
    void MarkResolved(Guid proposalId, Guid assetId);
}
