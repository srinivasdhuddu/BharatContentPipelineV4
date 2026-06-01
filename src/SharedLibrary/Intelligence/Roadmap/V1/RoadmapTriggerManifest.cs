// Bharat Cinema OS · Roadmap trigger-phrase manifest (signed bundle).
//
// Bundles the 11 RoadmapTriggerBinding rows (Roadmap A master +
// sub-phases B/B+/C/D/E/F, Roadmap B, Roadmap C, Roadmap D, and
// the final-deploy handshake) under one master signature.
//
// Schema = "rcos.roadmap.trigger.manifest.v1".
// Reason-trace Ns = "rcos.roadmap.trigger.manifest".

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Roadmap.V1;

public sealed record RoadmapTriggerManifest(
    string                              Schema,
    IReadOnlyList<RoadmapTriggerBinding> Bindings,
    int                                 BindingCount,
    string                              ManifestHashBlake2b,
    string                              SignatureHex)
{
    public const string SchemaTag = "rcos.roadmap.trigger.manifest.v1";

    /// <summary>Pinned count: 11 trigger phrases per 09_ROADMAP.md.</summary>
    public const int ExpectedBindingCount = 11;
}
