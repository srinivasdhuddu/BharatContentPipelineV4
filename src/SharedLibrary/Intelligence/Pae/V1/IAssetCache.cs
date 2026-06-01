// Bharat Cinema OS - ProceduralAssetEngine - AssetCache surface.
//
// The Stream-11 deepening promised in
// src/MyBrotherMemory/13_PROCEDURAL_ASSET_NOTE.md §3.4.
//
// Content-addressed by AssetRequest.RequestHashBlake2b. Two
// implementations ship together:
//
//   • InMemoryAssetCache   — pure dictionary, charter-filter-safe;
//                            used by the deterministic test suite
//                            and any caller that wants ephemeral
//                            warm-reuse without touching SQL.
//   • SqlServerAssetCache  — durable, content-addressed rows in
//                            the [pae] schema of the existing
//                            BharatPipelineV3 database (see
//                            docker-compose.yml `bharat_sqlserver`).
//
// Both implementations VERIFY the stored AssetManifest signature on
// every read. A row whose signature no longer verifies under the
// supplied public-key pair (e, n) is treated as tampered: it is
// evicted with reason-trace "rcos.pae.cache|tampered-row-evicted"
// and TryGet returns null. Storage is not authority; signing is.
//
// Reason-trace Ns = "rcos.pae.cache".

namespace SharedLibrary.Intelligence.Pae.V1;

/// <summary>
/// Warm-reuse store for procedurally-emitted assets. Content-
/// addressed by AssetRequest.RequestHashBlake2b (the Blake2b-256
/// of the canonical-JSON request). All implementations are
/// verify-on-read; tampered rows auto-evict.
/// </summary>
public interface IAssetCache
{
    /// <summary>
    /// Return the cached EngineEmission whose AssetRequest hash
    /// matches <paramref name="requestHashBlake2b"/>, or null on
    /// miss / tamper-eviction.
    /// </summary>
    EngineEmission? TryGet(string requestHashBlake2b);

    /// <summary>
    /// Store a signed request + its engine emission. Idempotent on
    /// RequestHashBlake2b — a repeat Put with the same key + same
    /// payload is a no-op; a Put with the same key + different
    /// payload is refused (content-addressed contract).
    /// </summary>
    void Put(AssetRequest signedRequest, EngineEmission emission);
}
