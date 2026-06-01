// Bharat Cinema OS · E33 — No-Illusion Performance Contract receipt.

namespace SharedLibrary.Intelligence.NoIllusion.V1;

/// <summary>
/// Signed declaration of cinematic-performance contract for one output.
/// Slideshow is the only exempt mode; every other output MUST declare
/// non-trivial kinds across all five axes.
/// </summary>
public sealed record NoIllusionContractReceipt(
    string Schema,
    PerformanceContractTag ContractTag,
    string CharacterMotionKind,
    string LipsyncKind,
    string EnvironmentMotionKind,
    string BgmKind,
    string VfxKind,
    string ContractHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.contract.noillusion.v1";

    public const string BgmKindAdaptiveOrchestrated = "adaptive-orchestrated";
    public const string VfxKindRuntimeEmergent = "runtime-emergent";

    public const string SlideshowSentinel = "slideshow";
}
