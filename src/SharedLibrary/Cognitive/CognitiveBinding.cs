namespace SharedLibrary.Cognitive;

/// <summary>
/// LEVEL3 Phase 15 — global toggle for the legacy <c>cil.digest:&lt;short&gt;</c>
/// PrimitiveCallCounts entry.
///
/// Phase 15 promotes the cognitive bundle hash to a first-class field on
/// <see cref="SharedLibrary.Provenance.ProvenanceClaim"/>. To keep
/// migration safe, the legacy short-digest counter key is retained for
/// one cycle behind this toggle (default <c>true</c>). Set to <c>false</c>
/// to drop the legacy key once all downstream verifiers consume the
/// new structured field.
///
/// Pure stateless — the toggle is a single mutable bool guarded by no
/// concurrency primitive because it is only flipped at process startup
/// (e.g. test fixtures or feature flags).
/// </summary>
public static class CognitiveBinding
{
    /// <summary>
    /// When <c>true</c> (default), <see cref="CilExternalUserFlow"/>
    /// keeps writing <c>cil.digest:&lt;short&gt;</c> into
    /// <see cref="SharedLibrary.Provenance.PublishSagaRequest.PrimitiveCallCounts"/>.
    /// When <c>false</c>, only the first-class
    /// <see cref="SharedLibrary.Provenance.ProvenanceClaim.CognitiveBundleHash"/>
    /// field carries the binding.
    /// </summary>
    public static bool LegacyShortDigest { get; set; } = true;
}
