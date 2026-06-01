using SharedLibrary.Enums;
using SharedLibrary.Models.World;

namespace TimelineService.Services;

public interface ICameraPolicy
{
    /// <summary>
    /// Innovation #4 — emotion-synced cinematography. Returns keyframes for a single
    /// scene window in absolute timeline ms. Joy = wider/faster; grief = slow push-in;
    /// fear/tension = shake; triumph = reveal pull-back; wonder = gentle dolly.
    /// </summary>
    IReadOnlyList<CameraKeyframe> KeyframesFor(
        EmotionTag emotion,
        MovementIntensity intensity,
        double startMs,
        double durationMs);
}

public sealed class EmotionDrivenCameraPolicy : ICameraPolicy
{
    public IReadOnlyList<CameraKeyframe> KeyframesFor(
        EmotionTag emotion,
        MovementIntensity intensity,
        double startMs,
        double durationMs)
    {
        if (durationMs <= 0) return Array.Empty<CameraKeyframe>();

        var end = startMs + durationMs;
        var mid = startMs + durationMs * 0.5;

        // Base magnitudes chosen so FFmpeg zoompan can consume them unchanged.
        (double zStart, double zEnd, double panX, double panY, double shake) = emotion switch
        {
            EmotionTag.Joy      => (1.00, 1.08,  0.02, -0.01, 0.0),
            EmotionTag.Hope     => (1.00, 1.04,  0.00, -0.01, 0.0),
            EmotionTag.Calm     => (1.00, 1.02,  0.00,  0.00, 0.0),
            EmotionTag.Wonder   => (1.00, 1.06, -0.01,  0.00, 0.0),
            EmotionTag.Devotion => (1.05, 1.00,  0.00, -0.02, 0.0),
            EmotionTag.Triumph  => (1.15, 1.00,  0.00,  0.00, 0.0),   // pull-back reveal
            EmotionTag.Tension  => (1.02, 1.06,  0.00,  0.00, 0.3),
            EmotionTag.Fear     => (1.05, 1.12,  0.00,  0.00, 0.6),
            EmotionTag.Anger    => (1.04, 1.10,  0.01,  0.00, 0.5),
            EmotionTag.Grief    => (1.00, 1.06,  0.00,  0.01, 0.0),   // slow push-in
            _                   => (1.00, 1.04,  0.00,  0.00, 0.0)
        };

        // Intensity modulates rate of zoom + shake. Higher intensity = more kinetic.
        var intensityScale = intensity switch
        {
            MovementIntensity.Still    => 0.5,
            MovementIntensity.Subtle   => 0.8,
            MovementIntensity.Moderate => 1.0,
            MovementIntensity.Vigorous => 1.2,
            MovementIntensity.Extreme  => 1.5,
            _ => 1.0
        };
        zEnd = zStart + (zEnd - zStart) * intensityScale;
        shake *= intensityScale;

        return new[]
        {
            new CameraKeyframe(startMs, panX * 0.0, panY * 0.0, zStart,                 shake * 0.5),
            new CameraKeyframe(mid,     panX * 0.5, panY * 0.5, Mid(zStart, zEnd),      shake),
            new CameraKeyframe(end,     panX,       panY,       zEnd,                    shake * 0.8),
        };
    }

    private static double Mid(double a, double b) => a + (b - a) * 0.5;
}
