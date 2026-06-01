// Bharat Cinema OS · E26 — Render-tier Plugin Contract.
// External render tiers (claymation, ASCII, ...) addable without
// kernel touch. Manifest + Contract both signed.

namespace SharedLibrary.Intelligence.Plugin.V1;

public sealed record RenderPluginManifest(
    string Schema,
    string PluginId,
    string PluginName,
    string RenderTierTag,
    string Version,
    string CapabilitiesHashBlake2b,
    string KernelCompatTag,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.plugin.manifest.v1";
}

public sealed record RenderPluginContract(
    string Schema,
    string PluginId,
    string ManifestHashBlake2b,
    string AcceptedKernelCompatTag,
    string ContractHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.plugin.contract.v1";
}
