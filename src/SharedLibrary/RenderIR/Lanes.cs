namespace SharedLibrary.RenderIR;

/// <summary>
/// Canonical lane numbers from spec §3.7. Fixed IDs — additions allowed but
/// existing IDs must never change (FFmpeg filter chains index by number).
///
/// CL.7 — moved from <c>TimelineService.Services.Lanes</c> to SharedLibrary
/// alongside <see cref="DefaultRenderIRCompiler"/> so that VideoLabService and
/// any future RenderIR-aware service can share the same lane numbering without
/// taking a compile-time reference on TimelineService (§2.6).
/// </summary>
public static class Lanes
{
    public const int SkyBg          = 0;
    public const int Midground      = 1;
    public const int WeatherResidue = 2;
    public const int Characters     = 3;
    public const int Props          = 4;
    public const int Fx             = 5;
    public const int Camera         = 6;   // reserved — camera rendered via CameraKeyframe[]
    public const int Captions       = 7;
    public const int Sfx            = 8;
    public const int Music          = 9;
    public const int Voice          = 10;

    public const int Min = 0;
    public const int Max = 10;
}
