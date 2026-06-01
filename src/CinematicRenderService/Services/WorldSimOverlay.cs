using System.Globalization;
using System.Text;

namespace CinematicRenderService.Services;

/// <summary>
/// Slice 8 WorldSim — converts abstract FX kinds (from TimelineService's weather
/// residue lane L2) into real ffmpeg particle overlay filter graphs. Every kind
/// maps to a deterministic filtergraph fragment the FfmpegCommandBuilder chains
/// on top of the layer composite.
/// </summary>
public interface IWorldSimOverlay
{
    /// <summary>
    /// Appends a weather/particle filter producing a labelled overlay source, then
    /// blends it over <paramref name="baseLabel"/> into a new label. Returns the
    /// resulting label (same as baseLabel if the kind is unknown / disabled).
    /// </summary>
    string EmitOverlay(
        StringBuilder filterComplex,
        string kind,
        int w,
        int h,
        int fps,
        double durSec,
        double intensity,
        string baseLabel,
        int uniqueId);
}

public sealed class DefaultWorldSimOverlay : IWorldSimOverlay
{
    public string EmitOverlay(
        StringBuilder fc,
        string kind,
        int w,
        int h,
        int fps,
        double durSec,
        double intensity,
        string baseLabel,
        int uniqueId)
    {
        if (string.IsNullOrWhiteSpace(kind) || intensity <= 0)
            return baseLabel;

        var k = kind.ToLowerInvariant();
        var src   = $"ws{uniqueId:x}s";
        var mask  = $"ws{uniqueId:x}m";
        var merge = $"ws{uniqueId:x}o";
        var size  = $"{w}x{h}";
        var dur   = durSec.ToString("F3", CultureInfo.InvariantCulture);
        var inten = Clamp01(intensity).ToString("F3", CultureInfo.InvariantCulture);

        switch (k)
        {
            case "rain-light":
            case "rain-heavy":
            {
                // Animated noise → threshold to sparse streaks → vertical blur = rain lines.
                var alpha = (k == "rain-heavy" ? 0.55 : 0.32) * Clamp01(intensity);
                var blur  = k == "rain-heavy" ? "12" : "8";
                fc.Append(CultureInfo.InvariantCulture,
                    $"color=c=black@0:s={size}:d={dur}:r={fps},noise=alls=48:allf=t+u,format=gray,");
                fc.Append(CultureInfo.InvariantCulture,
                    $"lutyuv=y='if(gt(val,220),255,0)',boxblur=1:{blur}[{src}];");
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{src}]format=yuva420p,colorchannelmixer=aa={alpha:F3}[{mask}];");
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{baseLabel}][{mask}]overlay=shortest=1[{merge}];");
                return merge;
            }
            case "snow":
            {
                var alpha = 0.45 * Clamp01(intensity);
                fc.Append(CultureInfo.InvariantCulture,
                    $"color=c=black@0:s={size}:d={dur}:r={fps},noise=alls=36:allf=t,format=gray,");
                fc.Append(CultureInfo.InvariantCulture,
                    $"lutyuv=y='if(gt(val,235),255,0)'[{src}];");
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{src}]format=yuva420p,colorchannelmixer=aa={alpha:F3}[{mask}];");
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{baseLabel}][{mask}]overlay=shortest=1[{merge}];");
                return merge;
            }
            case "fog":
            {
                var alpha = 0.38 * Clamp01(intensity);
                fc.Append(CultureInfo.InvariantCulture,
                    $"color=c=white@{alpha:F3}:s={size}:d={dur}:r={fps}[{src}];");
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{baseLabel}][{src}]overlay=shortest=1,boxblur=2:1[{merge}];");
                return merge;
            }
            case "sandstorm":
            {
                var alpha = 0.55 * Clamp01(intensity);
                fc.Append(CultureInfo.InvariantCulture,
                    $"color=c=0xC2A36A@{alpha:F3}:s={size}:d={dur}:r={fps},noise=alls=24:allf=t[{src}];");
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{baseLabel}][{src}]overlay=shortest=1[{merge}];");
                return merge;
            }
            case "wet-ground":
            {
                // Subtle bottom-half darken + gloss tint — no particles needed.
                var alpha = 0.22 * Clamp01(intensity);
                fc.Append(CultureInfo.InvariantCulture,
                    $"color=c=0x204060@{alpha:F3}:s={w}x{h / 2}:d={dur}:r={fps}[{src}];");
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{baseLabel}][{src}]overlay=x=0:y=H-h:shortest=1[{merge}];");
                return merge;
            }
            default:
                return baseLabel;
        }
    }

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
}
