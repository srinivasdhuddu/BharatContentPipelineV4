// Bharat Cinema OS — INTEL.7 (N18 Phase U Wave U.3) — IIntelSeedFactory.
//
// Universal-cast seed factory. Each registered story supplies its own
// deterministic seed bundle (identities + scenes + asset graph + ML
// training rows + lab feedback events). The harness scenarios resolve
// the active story's bundle through `IntelSeedData.Default` rather
// than reading hard-coded pilot anchors.
//
// Reason-trace Ns: cinema.intel.seed.factory.

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;

namespace SharedLibrary.Intelligence.Seed;

/// <summary>
/// Immutable, deterministic seed bundle for one story. All accessors
/// must return the same values on every call (same machine, same
/// build) so the INTEL.7 harness scenario can golden-snapshot them.
/// </summary>
public interface IIntelSeed
{
    /// <summary>Stable job-id GUID used to wire all bundle rows together.</summary>
    Guid SampleJobId { get; }

    /// <summary>Locked anchor identities (≥ 2 for cross-character validation).</summary>
    IReadOnlyList<CharacterIdentity> Identities { get; }

    /// <summary>Per-scene plan inputs (≥ 1 row).</summary>
    IReadOnlyList<SceneIntel> Scenes { get; }

    /// <summary>Critical-path asset graph. Builder pattern preserves the
    /// existing harness contract (graph is built fresh per call).</summary>
    AssetPriorityGraph BuildAssetGraph();

    /// <summary>Cold-start ML training rows (one per DecisionHead).</summary>
    IReadOnlyList<DecisionTrainingExample> ColdStartTrainingExamples();

    /// <summary>Seed lab-feedback events for the InMemoryFeedbackEngine round-trip.</summary>
    IReadOnlyList<LabFeedbackEvent> LabFeedbackEvents();
}

/// <summary>
/// Factory contract for resolving a registered story's seed bundle by
/// id. Implementations are signed and registered alongside the
/// `IStoryRegistry` (U.4 will wire this end-to-end). Until then the
/// `IntelSeedData.Default` swappable hook is the temporary seam.
/// </summary>
public interface IIntelSeedFactory
{
    IIntelSeed Create();
}
