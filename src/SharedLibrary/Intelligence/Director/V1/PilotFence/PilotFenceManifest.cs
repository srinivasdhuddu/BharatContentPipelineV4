// Bharat Cinema OS · PilotFence substrate · PF-3.
//
// Generic signed manifest. Carries one or more PilotFenceRule rows.
// Adding a new pilot = appending a row, NOT writing a new C# type.
//
// Reason-trace Ns = "cinema.pf.manifest".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

using System.Collections.Generic;

public sealed record PilotFenceManifest(
    string                          Schema,
    string                          ManifestVersion,
    int                             RuleCount,
    IReadOnlyList<PilotFenceRule>   Rules,
    string                          ManifestHashBlake2b,
    string                          SignatureHex)
{
    public const string SchemaTag = "cinema.pf.manifest.v1";
}
