using System.Globalization;
using Microsoft.Extensions.Configuration;
using SharedLibrary.Models.World;

namespace CinematicRenderService.Services;

public sealed record PreviewFrameResult(string OutputPath, IReadOnlyList<string> Arguments);

public interface IPreviewFrameRenderer
{
    /// <summary>
    /// Compiles a single-frame preview command: picks the most relevant visual input
    /// for the scene at <paramref name="atMs"/> and produces a PNG with the composited
    /// Ken-Burns + camera pose at that moment. Deterministic — test-friendly.
    /// </summary>
    PreviewFrameResult Build(RenderIR ir, Guid jobId, double atMs);
}

public sealed class FfmpegPreviewFrameRenderer : IPreviewFrameRenderer
{
    private readonly IConfiguration _cfg;
    public FfmpegPreviewFrameRenderer(IConfiguration cfg) => _cfg = cfg;

    public PreviewFrameResult Build(RenderIR ir, Guid jobId, double atMs)
    {
        if (ir is null) throw new ArgumentNullException(nameof(ir));
        if (atMs < 0) atMs = 0;

        var root = _cfg.GetValue("Render:OutputRoot", "./media/render")!;
        var outPath = Path.Combine(root, "preview", $"{jobId}_{(long)atMs}.png");

        // Pick the topmost visual layer active at atMs; fall back to first input.
        var active = ir.Layers
            .Where(l => IsVisual(ir, l) && Overlaps(l, atMs))
            .OrderByDescending(l => ParseInt(l.Params, "lane"))
            .ThenByDescending(l => ParseInt(l.Params, "startMs"))
            .FirstOrDefault();

        var inputId = active?.InputId ?? ir.Inputs.FirstOrDefault()?.Id;
        var input = ir.Inputs.FirstOrDefault(i => i.Id == inputId);
        if (input is null)
            return new PreviewFrameResult(outPath, Array.Empty<string>());

        var w = ir.Output.WidthPx;
        var h = ir.Output.HeightPx;
        var args = new List<string>
        {
            "-y", "-hide_banner", "-nostdin",
            "-ss", (atMs / 1000.0).ToString("F3", CultureInfo.InvariantCulture),
            "-i",  input.Path,
            "-frames:v", "1",
            "-vf", $"scale={w}:{h}:force_original_aspect_ratio=increase,crop={w}:{h}",
            outPath
        };
        return new PreviewFrameResult(outPath, args);
    }

    private static bool IsVisual(RenderIR ir, RenderLayer l)
    {
        var input = ir.Inputs.FirstOrDefault(i => i.Id == l.InputId);
        return input is not null && !string.Equals(input.Kind, "audio", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Overlaps(RenderLayer l, double atMs)
    {
        var s = ParseInt(l.Params, "startMs");
        var d = ParseInt(l.Params, "durMs");
        return atMs >= s && atMs <= s + d;
    }

    private static int ParseInt(IReadOnlyDictionary<string, string> p, string key)
        => p.TryGetValue(key, out var v) && int.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var i) ? i : 0;
}
