// AI.1–AI.7, AI.9 — Asset Intelligence sub-pipeline interfaces.
//
// All implementations live in either:
//   • SharedLibrary.Intelligence.Assets (heuristic cold-start variants — this folder), or
//   • AssetIntelligenceService.Services (production variants with EF, HTTP, AMQP).
//
// Compile-time deps: SharedLibrary only (per §2.6 + tracker AI.0 row).
// Runtime deps: HTTP to AssetFactoryService + VoiceService, AMQP to blender-worker.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Asset.V1;

namespace SharedLibrary.Intelligence.Assets;

// ─── AI.1 — AssetPlanner ──────────────────────────────────────────────────────

/// <summary>
/// Takes a script-locked job and produces an <see cref="AssetManifestV1"/>.
/// Cold-start (<see cref="HeuristicAssetPlanner"/>) parses character names + scene
/// references via regex; production (<c>LlmAssetPlanner</c> at AI.1+) calls
/// <c>gpt-5.2-chat</c> with the ontology-constrained prompt.
/// </summary>
public interface IAssetPlanner
{
    Task<AssetManifestV1> PlanAsync(
        Guid jobId,
        string scriptText,
        string primaryLanguage,
        IReadOnlyList<string> languages,
        CancellationToken ct);
}

// ─── AI.2 — AvailabilityProbe ─────────────────────────────────────────────────

/// <summary>
/// Three-stage probe per asset item.  Cold-start (<see cref="ExactKeyAvailabilityProbe"/>)
/// implements stage 1 only; stages 2 (CLIP cosine ≥ 0.92) and 3 (LLM story-fit)
/// land at MLN.1 and AI.8 respectively.
/// </summary>
public interface IAvailabilityProbe
{
    Task<AssetResolution> ProbeAsync(Guid jobId, Guid manifestId, AssetItem item, CancellationToken ct);
}

// ─── AI.3 — EtaCalculator ─────────────────────────────────────────────────────

/// <summary>
/// Computes <c>EtaRange { P50, P90, PrimaryLanguage, NativityWeighted }</c> from
/// missing-item count × per-(kind, nativity) avg + queue depth.  Per-pair averages
/// live in <c>ai.GenerationStats</c>; cold-start (<see cref="HeuristicEtaCalculator"/>)
/// uses the static defaults seeded at AI.0.
/// </summary>
public interface IEtaCalculator
{
    Task<EtaRange> EstimateAsync(
        AssetManifestV1 manifest,
        IReadOnlyList<AssetResolution> resolutions,
        int currentQueueDepth,
        CancellationToken ct);
}

// ─── AI.5 — AssetWorkerPool ───────────────────────────────────────────────────

/// <summary>
/// Submitted to <see cref="IAssetWorkerPool.EnqueueAsync"/> per <c>Miss</c> resolution.
/// One job → one terminal asset.
/// </summary>
public sealed record AssetGenerationJob(
    Guid JobId,
    Guid ManifestId,
    Guid GenerationJobId,
    AssetItem Item,
    int AttemptNumber,
    DateTime EnqueuedAtUtc);

/// <summary>Bounded async queue.  Production impl wraps Hangfire (per AI.5 row);
/// cold-start (<c>InMemoryAssetWorkerPool</c>) uses a <see cref="System.Threading.Channels.Channel{T}"/>.</summary>
public interface IAssetWorkerPool
{
    int CurrentQueueDepth { get; }
    Task EnqueueAsync(AssetGenerationJob job, CancellationToken ct);
}

// ─── AI.6 — GlobalLibrarian ───────────────────────────────────────────────────

/// <summary>
/// Single writer to <c>bharat_media/assets/{kind}/{name}/v{n}/</c> + <c>ai.AssetRegistry</c>.
/// BGM is the registry-skip exception: <see cref="RegisterAsync"/> returns null for
/// <see cref="AssetKind.Bgm"/> (the BGM pool is licensed-pool-only, never promoted from a job).
/// </summary>
public interface IGlobalLibrarian
{
    /// <summary>
    /// Promotes a generated asset into the global library.  Returns null for BGM.
    /// Throws if <paramref name="sourcePath"/> doesn't exist on disk.
    /// </summary>
    Task<AssetRegistryEntry?> RegisterAsync(
        AssetKind kind,
        string name,
        string nativity,
        string styleHash,
        string sourceAbsolutePath,
        CancellationToken ct);

    /// <summary>Probe stage 1 — exact-key lookup.</summary>
    Task<AssetRegistryEntry?> FindByKeyAsync(
        AssetKind kind, string name, string nativity, string styleHash, CancellationToken ct);
}

// ─── AI.7 — ReadinessGate ─────────────────────────────────────────────────────

/// <summary>
/// Tracks per-job resolution state.  Records every probe + completion event;
/// emits <see cref="AssetReadyEvent"/> when the resolution count reaches the
/// manifest's <c>Items.Count</c>.  In-process today (<c>InProcessReadinessGate</c>);
/// SQL-backed durable variant lands at AI.x+ (survives service restart).
/// </summary>
public interface IReadinessGate
{
    /// <summary>Register a manifest.  Idempotent on re-registration.</summary>
    Task RegisterManifestAsync(AssetManifestV1 manifest, CancellationToken ct);

    /// <summary>
    /// Record one resolution.  When the running tally for the job hits 100 % terminal,
    /// returns the <see cref="AssetReadyEvent"/> the caller MUST publish on the bus
    /// (so this method stays pure-in-process and the bus binding is at the call-site).
    /// </summary>
    Task<AssetReadyEvent?> RecordResolutionAsync(AssetResolution resolution, CancellationToken ct);
}

// ─── AI.9 — JobWorkspaceBuilder ───────────────────────────────────────────────

/// <summary>
/// Creates <c>bharat_media/jobs/{jobId}/</c> as a symlink view over the global
/// library.  Returns the absolute path to the workspace root.  Idempotent.
/// Architectural test <c>JobWorkspace_IsSymlinkView_Test</c> asserts the resulting
/// directory is composed of <see cref="System.IO.FileAttributes.ReparsePoint"/>
/// entries (so job deletion never destroys an asset).
/// </summary>
public interface IJobWorkspaceBuilder
{
    Task<string> BuildAsync(
        Guid jobId,
        AssetManifestV1 manifest,
        IReadOnlyDictionary<string, AssetRegistryEntry> resolved,
        CancellationToken ct);
}
