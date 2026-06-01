// AL9 — Asset Library v2 · Cultural Drift Detector contracts.
//
// Pure data + interfaces.  Sealed records, primary-ctor only.  No
// EF / DbContext touch at this phase — production binding goes
// downstream against ai.AssetGenerationProposals; tests use the
// in-mem store from AssetLibraryV9DriftAndProvenanceTests.
//
// Reason-trace namespaces:
//   • asset.drift.detector — proposals emitted by CulturalDriftDetector
//   • asset.drift.store    — store-side mutations (Add/Approve/Reject)

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Drift;

/// <summary>
/// Lifecycle of a drift-driven proposal.  Pending → operator UI
/// (LabService extension) routes to either Approved (enqueues factory)
/// or Rejected (audit trail).  Never silently auto-approved.
/// </summary>
public enum ProposalStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

/// <summary>
/// One drift proposal.  Evidence is the set of cross-nativity
/// <c>AssetUsageEvent.AssetId</c> values that triggered the alarm —
/// the operator UI can replay them for the human reviewer.
/// </summary>
/// <param name="ProposalId">Stable proposal id (deterministic v5 from spec + evidence).</param>
/// <param name="Spec">Generation request the detector wants the factory to fulfil.</param>
/// <param name="EvidenceAssetIds">Distinct asset ids whose use drove the proposal.</param>
/// <param name="MismatchCount">Total cross-nativity event count observed (≥ threshold).</param>
/// <param name="Reason">Reason-trace string; always begins with <c>"asset.drift.detector"</c>.</param>
public sealed record AssetGenerationProposal(
    Guid ProposalId,
    GenerationSpec Spec,
    ImmutableArray<Guid> EvidenceAssetIds,
    int MismatchCount,
    string Reason);

/// <summary>
/// Append + transition store for drift proposals.  Production binds
/// EF over <c>ai.AssetGenerationProposals</c>; tests pass an in-mem
/// dictionary.  All methods MUST be thread-safe.  Approve / Reject are
/// idempotent for the same target status; transition Approved↔Rejected
/// throws (no silent re-route).
/// </summary>
public interface IAssetGenerationProposalStore
{
    /// <summary>Insert a Pending proposal.  Returns false if the same
    /// <see cref="AssetGenerationProposal.ProposalId"/> is already present.</summary>
    bool Add(AssetGenerationProposal proposal);

    /// <summary>Snapshot of every proposal in insertion order.</summary>
    IReadOnlyList<AssetGenerationProposal> All();

    /// <summary>Snapshot of all <see cref="ProposalStatus.Pending"/> proposals.</summary>
    IReadOnlyList<AssetGenerationProposal> Pending();

    /// <summary>Current status for the given proposal id.</summary>
    ProposalStatus StatusOf(Guid proposalId);

    /// <summary>Transition Pending → Approved.</summary>
    void Approve(Guid proposalId);

    /// <summary>Transition Pending → Rejected.</summary>
    void Reject(Guid proposalId);
}
