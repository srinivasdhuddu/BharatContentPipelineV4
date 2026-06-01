// Cinema OS A.6 (KAN-6) — Environment template + matte contracts.

namespace SharedLibrary.Environments;

/// <summary>HTTP body for <c>POST /env/build</c> on EnvironmentFactoryService.</summary>
public sealed record EnvBuildRequest(
    string EnvId,
    string? HdriPath = null,
    string? OutputDir = null);

/// <summary>HTTP response for <c>POST /env/build</c>.</summary>
public sealed record EnvBuildResponse(
    string EnvId,
    string TemplateBlendPath,
    string ThumbnailPath,
    double DurationSec);

/// <summary>One pre-cached matte painting + its parallax-ready depth/layer split.</summary>
public sealed record EnvMatte(
    int Index,
    string MattePngPath,
    string? DepthPngPath,
    string? LayerSplitJsonPath,
    string Prompt,
    long Seed);

/// <summary>The full environment bundle — registered into the AssetBible.</summary>
public sealed record EnvironmentBundle(
    string EnvId,
    string DisplayName,
    string TemplateBlendPath,
    string ThumbnailPath,
    IReadOnlyList<string> Hdris,
    IReadOnlyList<EnvMatte> Mattes,
    DateTimeOffset GeneratedUtc);

/// <summary>HTTP body for <c>POST /api/environment/matte</c> on AssetFactoryService.</summary>
public sealed record EnvMatteGenerateRequest(
    string EnvId,
    int Index,
    string Prompt,
    string? LoraFileName = null,
    long Seed = 0);
