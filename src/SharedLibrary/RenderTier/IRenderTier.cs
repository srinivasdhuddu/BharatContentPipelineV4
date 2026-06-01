// Cinema OS — Render Tier abstraction.
// Phase X ships LocalCinemaTier (live, laptop GPU). Phase Y plugs in RemoteCinemaTier
// (Hunyuan / CogVideoX / Hallo3 on RunPod or owned 4090/5090) without UX rewrite.
// The UX surfaces tiers as a dropdown; disabled tiers render disabled-with-tooltip.

namespace SharedLibrary.RenderTier;

/// <summary>
/// A render tier represents a hardware/quality target — Fast Preview, Cinema X (laptop),
/// Cinema Y (remote/owned datacenter). Tiers are pluggable behind <see cref="IRenderTier"/>
/// so Phase Y arrives as a config flip, not a re-architecture.
/// </summary>
public interface IRenderTier
{
    /// <summary>Stable id used in config and UX (e.g. "cinema-x", "cinema-y", "fast-preview").</summary>
    string Id { get; }

    /// <summary>Human-readable label for UX dropdowns.</summary>
    string DisplayName { get; }

    /// <summary>True if this tier is currently usable on the host (drivers, weights, hardware).</summary>
    bool IsAvailable { get; }

    /// <summary>If <see cref="IsAvailable"/> is false, why. Surfaced as tooltip in UX.</summary>
    string? UnavailableReason { get; }

    /// <summary>Approximate per-minute render budget on this tier, for UX hints.</summary>
    TimeSpan ApproxRenderTimePerMinute { get; }
}

/// <summary>Phase X tier: laptop-local. RTX 3070 8GB + i7 + 32GB RAM. Always available.</summary>
public sealed class LocalCinemaTier : IRenderTier
{
    public string Id => "cinema-x";
    public string DisplayName => "Cinema X (Local)";
    public bool IsAvailable => true;
    public string? UnavailableReason => null;
    public TimeSpan ApproxRenderTimePerMinute => TimeSpan.FromMinutes(8);
}

/// <summary>
/// Phase Y tier: remote (RunPod A100/H100) or owned 4090/5090. Stub — disabled until
/// configuration provides credentials and capability probe succeeds. Wired now so
/// the UX can show it as a disabled option, not added later.
/// </summary>
public sealed class RemoteCinemaTier : IRenderTier
{
    public string Id => "cinema-y";
    public string DisplayName => "Cinema Y (Remote)";
    public bool IsAvailable => false;
    public string? UnavailableReason =>
        "Phase Y: requires RunPod credentials or local RTX 4090/5090. Configure RenderTier:CinemaY in appsettings to enable.";
    public TimeSpan ApproxRenderTimePerMinute => TimeSpan.FromMinutes(2);
}

/// <summary>Cheapest tier — slideshow / FFmpeg only, no GPU model loads. Always available.</summary>
public sealed class FastPreviewTier : IRenderTier
{
    public string Id => "fast-preview";
    public string DisplayName => "Fast Preview";
    public bool IsAvailable => true;
    public string? UnavailableReason => null;
    public TimeSpan ApproxRenderTimePerMinute => TimeSpan.FromMinutes(1);
}
