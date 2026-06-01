namespace SharedLibrary.Enums;

/// <summary>
/// Render modes a pipeline job can target. Flags — modes compose.
/// Slideshow is the safe default and delegates to VideoService (Shotstack).
/// All other modes route to CinematicRenderService.
/// </summary>
[Flags]
public enum RenderMode
{
    /// <summary>Classic Shotstack-based slideshow. Zero-regression default.</summary>
    Slideshow         = 0,

    /// <summary>FFmpeg parallax BG/MID/FG + Ken Burns camera motion.</summary>
    Parallax2_5D     = 1 << 0,

    /// <summary>Adds weather / particle / FX overlays (rain, fog, fire, snow).</summary>
    WorldSim          = 1 << 1,

    /// <summary>Adds sprite-sequence character animation (walk / run / idle / viseme).</summary>
    CharacterAnimated = 1 << 2,

    /// <summary>Blender parametric render — high-quality 3D for complex scenes (INTEL.2 gap 2).</summary>
    BlenderParametric = 1 << 3,

    /// <summary>Blender procedurally-directed render — emotion-driven cinematography (INTEL.2 gap 2).</summary>
    BlenderAutoDirected = 1 << 4,

    /// <summary>Cinema OS Phase X: full Blender 3D scene with rigged characters (Auto-Rig Pro + Mixamo).</summary>
    Cinematic3D       = 1 << 5,

    /// <summary>Cinema OS Phase X: portrait/close-up talking head (LivePortrait 2D or Auto-Rig Pro 3D visemes).</summary>
    TalkingCharacter  = 1 << 6,

    /// <summary>Cinema OS Phase X: composite of Parallax2_5D + Cinematic3D + TalkingCharacter, dispatched per beat.</summary>
    Hybrid            = Parallax2_5D | Cinematic3D | TalkingCharacter
}

/// <summary>
/// Helpers for <see cref="RenderMode"/>.
/// </summary>
public static class RenderModeExtensions
{
    /// <summary>True if the job uses any cinematic (non-Slideshow) mode.</summary>
    public static bool IsCinematic(this RenderMode m) =>
        (m & (RenderMode.Parallax2_5D | RenderMode.WorldSim | RenderMode.CharacterAnimated
              | RenderMode.BlenderParametric | RenderMode.BlenderAutoDirected
              | RenderMode.Cinematic3D | RenderMode.TalkingCharacter)) != 0;

    /// <summary>True if the job uses the slideshow path (exclusively or as hybrid).</summary>
    public static bool UsesSlideshow(this RenderMode m) =>
        m == RenderMode.Slideshow || (m.HasFlag(RenderMode.Slideshow));

    /// <summary>
    /// WorldSim and CharacterAnimated depend on Parallax2_5D. Normalize by turning it on.
    /// </summary>
    public static RenderMode Normalize(this RenderMode m)
    {
        if (m == RenderMode.Slideshow) return m;
        if ((m & (RenderMode.WorldSim | RenderMode.CharacterAnimated)) != 0)
            m |= RenderMode.Parallax2_5D;
        return m;
    }
}
