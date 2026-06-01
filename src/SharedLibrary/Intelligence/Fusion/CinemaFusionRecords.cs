// Bharat Cinema OS · Fusion F1 — CinemaFusionBundle records.
//
// Per docs/CINEMA_OS_FUSION_LOCK_PLAN.md §Phases F1.
//
// These records describe the runtime contract by which the three
// Stage-1 pillars (Cinema OS Meaning Stack P0e..P0k, Asset Library
// AL1..AL10, Tier C render C1..C8) communicate to produce one signed
// cinema-grade story. F1 ships ONLY the records + signing helper.
// F2..F6 ship the producers / adapters / orchestrator behind their
// own operator trigger phrases.
//
// Sealed records, primary-constructor only (Lock-Practice Charter #6).
// Equality is structural so canonical-JSON signing is stable across
// runs (charter #4 determinism contract).
//
// Five CIL constraints carried at the seam (per fusion lock plan §10):
//   #1 Proposal-only — none of these records mutate any pillar; they
//      transport hashes + reasons only. Mutation belongs to the
//      pillar itself, not the fusion bundle.
//   #2 Seed-replayable cache key — each slice carries the trace id
//      so a caller can key any cache by (TraceId, Seed). The cache
//      store itself is not implemented here.
//   #3 Counterfactual — the reflect slice surfaces the verdict hash
//      whose canonical bytes contain the per-axis counterfactuals.
//   #4 Privacy budget — the bundle's PrivacyFrozen flag is the
//      OR of every slice's frozen state; F5 enforces short-circuit.
//   #5 Provenance — ReflectSlice.CognitiveBundleHashHex is the value
//      a downstream ProvenanceClaim must embed verbatim.
//
// HONEST SCOPE (charter #12): F1 does not call any pillar. It defines
// only the data shape + signing surface. Wiring is F2..F6.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Fusion;

/// <summary>
/// Deterministic per-story trace identifier threading every pillar's
/// Reason string. Computed once by F2 (via
/// <see cref="CinemaFusionBundleOps.NewTraceId"/>) and propagated
/// through AL10, render slice, and P0k.
/// </summary>
public sealed record KernelTraceId(string Value);

/// <summary>
/// Output of F2 <c>MeaningBundleProducer</c> — a signed digest of the
/// P0e→P0j chain. Each Hash* field is the Blake2b-256 hex of the
/// canonical JSON of that pillar's primary output.
/// </summary>
public sealed record MeaningBundle(
    KernelTraceId TraceId,
    string FieldHashHex,
    string SymbolHashHex,
    string WorldTickHashHex,
    string TensorHashHex,
    string BeatHashHex,
    string MusicHashHex,
    string Reason);

/// <summary>
/// Output of AL10 <c>GlobalLibrarian.ResolveBatch</c> as seen by the
/// fusion seam. <see cref="ResolutionTraceHashHex"/> binds the full
/// upstream librarian trace; the resolved paths are the strings the
/// render slice will pass to the dispatcher.
/// </summary>
public sealed record AssetSlice(
    KernelTraceId TraceId,
    ImmutableArray<string> ResolvedAssetPaths,
    ImmutableArray<string> ResolutionReasons,
    string ResolutionTraceHashHex,
    string Reason);

/// <summary>
/// Output of F4 <c>IRenderSliceProducer</c>. Carries the five honest
/// manifest fields the Tier C plan requires plus a hash of the
/// emitted manifest.json so tampering is detectable downstream.
/// </summary>
public sealed record RenderSlice(
    KernelTraceId TraceId,
    string Engine,
    string ScriptSource,
    ImmutableArray<string> CharacterBlends,
    string HdriEnv,
    ImmutableArray<int> CyclesShotIndices,
    string ManifestJsonHex,
    string Reason);

/// <summary>
/// Output of P0k <c>ReflectivePass.Evaluate</c> as seen by the fusion
/// seam. <see cref="CognitiveBundleHashHex"/> is the CIL #5 value
/// that the downstream <c>ProvenanceClaim.CognitiveBundleHash</c>
/// must embed verbatim. <see cref="VerdictHashHex"/> is Blake2b over
/// the full <c>ReflectiveVerdict</c> canonical JSON for tamper
/// detection.
/// </summary>
public sealed record ReflectSlice(
    KernelTraceId TraceId,
    string VerdictHashHex,
    string CognitiveBundleHashHex,
    string CacheKeyHex,
    bool PrivacyFrozen,
    double OverallResonance,
    string Reason);

/// <summary>
/// The fused, signable bundle. F5 <c>CinemaFusionOrchestrator</c>
/// produces this by chaining F2 → AL10 → F4 → P0k.
/// <see cref="PrivacyFrozen"/> is the OR of every slice's frozen
/// flag; under CIL #4 a frozen bundle must NOT trigger any asset
/// write or signed provenance — F5 enforces that, not F1.
/// </summary>
public sealed record CinemaFusionBundle(
    DateTimeOffset TimestampUtc,
    KernelTraceId TraceId,
    string Seed,
    MeaningBundle Meaning,
    AssetSlice Assets,
    RenderSlice Render,
    ReflectSlice Reflect,
    bool PrivacyFrozen,
    string Reason);

/// <summary>
/// Signed verdict wrapping a <see cref="CinemaFusionBundle"/>.
/// <see cref="CanonicalHashHex"/> is Blake2b over the canonical JSON
/// of the bundle. <see cref="SignatureHex"/> is the textbook-RSA
/// signature of that hash (fixture triple D=2753, E=17, N=3233 in
/// tests). Tampering with the bundle invalidates verification.
/// </summary>
public sealed record CinemaFusionVerdict(
    CinemaFusionBundle Bundle,
    string CanonicalHashHex,
    string SignatureHex,
    string Reason);
