// RCOS-L8.5 (KAN-355) — Realtime cinematic render path types.
//
// Encodes a Blender 4.5+ EEVEE-Next render path: Vulkan GPU backend,
// AgX/ACES view transform, per-hero light linking (4.3+), 4.5 physical
// light stops (temperature_K / exposure_EV / normalize), and the 5.1
// Raycast NPR contour lookdev (per BLENDER_CAPABILITY_AUDIT_2026 §8).
//
// Ns: cinema.rcos.renderpath

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.RenderPath.V1;

public enum RenderEngineBackend
{
    EeveeNextVulkan,
    EeveeNextOpenGl,
    CyclesGpuOptiX,
}

public enum ViewTransform
{
    AgX,
    Aces,
    Filmic,
}

public enum DisplayDevice
{
    SRGB,
    Rec709,
    P3D65,
}

public enum HeroLightRole
{
    Key,
    Fill,
    Rim,
    Hdri,
}

public sealed record LightLink(
    string Tag,
    HeroLightRole Role,
    int TemperatureKelvin,
    int ExposureEvThousandths,
    bool Normalize,
    string HeroCollectionTag,
    bool ShadowLinked)
{
    public const string SchemaTag = "cinema.rcos.renderpath.light.v1";
}

public sealed record MaterialLookDev(
    string Lookdev,                 // e.g. "npr-mythology", "photoreal"
    bool MultiScatterSss,
    int ThinFilmThicknessNm,
    bool RaycastNprContour)
{
    public const string SchemaTag = "cinema.rcos.renderpath.lookdev.v1";
}

public sealed record FrameBudget(
    int TargetFps,
    int TargetFrameMillis,
    int ColdStartBudgetMillis,
    int WarmCacheFrameMillis)
{
    public const string SchemaTag = "cinema.rcos.renderpath.budget.v1";

    /// <summary>Realtime acceptance: warm-cache frame time must not exceed target frame time.</summary>
    public bool MeetsRealtime => WarmCacheFrameMillis <= TargetFrameMillis;
}

public sealed record ColorPipeline(
    ViewTransform ViewTransform,
    string Look,
    DisplayDevice DisplayDevice,
    int ExposureEvThousandths,
    int GammaThousandths)
{
    public const string SchemaTag = "cinema.rcos.renderpath.color.v1";
}

public sealed record RealtimeRenderPathBundle(
    string Schema,
    string JobId,
    string WorldId,
    string ShotId,
    RenderEngineBackend Backend,
    string EnginePinVersion,
    ColorPipeline Color,
    ImmutableArray<LightLink> Lights,
    MaterialLookDev LookDev,
    FrameBudget Budget,
    bool RealtimeAccepted,
    string RenderScriptHashBlake2b,
    string ComposedAtUtcIso,
    string PathHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.renderpath.realtime.v1";
    public const string DefaultEnginePin = "blender-4.5";
}
