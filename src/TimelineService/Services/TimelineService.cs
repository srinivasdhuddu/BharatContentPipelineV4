using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using SharedLibrary.RenderIR;

namespace TimelineService.Services;

public interface ITimelineService
{
    /// <summary>
    /// Compile a WorldState end-to-end into (TimelineLayer, RenderIR). Deterministic.
    /// </summary>
    CompiledTimeline Compile(WorldState world);
}

public sealed record CompiledTimeline(TimelineLayer Timeline, RenderIR Render);

public sealed class DefaultTimelineService : ITimelineService
{
    private readonly ITrackCompiler _tracks;
    private readonly ICameraPolicy _camera;
    private readonly IRenderIRCompiler _ir;

    public DefaultTimelineService(
        ITrackCompiler tracks,
        ICameraPolicy camera,
        IRenderIRCompiler ir)
    {
        _tracks = tracks;
        _camera = camera;
        _ir     = ir;
    }

    public CompiledTimeline Compile(WorldState world)
    {
        var (tracks, fx, totalMs) = _tracks.Compile(world);

        // Emotion-synced cinematography: one camera sequence per scene based on its
        // dominant emotion + movement intensity. Concatenated in scene order so the
        // renderer can interpolate a continuous camera across scene boundaries.
        var cameras = new List<CameraKeyframe>();
        var scenes  = world.Script?.Scenes.OrderBy(s => s.Index).ToList() ?? new();
        foreach (var scene in scenes)
        {
            var emotion   = EmotionTag.Neutral;
            var intensity = MovementIntensity.Moderate;
            if (world.Reasoning?.PerScene.TryGetValue(scene.Id, out var sr) == true)
            {
                emotion   = sr.DominantEmotion;
                intensity = sr.Movement;
            }
            var kfs = _camera.KeyframesFor(
                emotion, intensity,
                startMs: scene.StartSec * 1000.0,
                durationMs: scene.DurationSec * 1000.0);
            cameras.AddRange(kfs);
        }

        var timeline = new TimelineLayer(tracks, cameras, fx, totalMs);
        var render   = _ir.Compile(world, timeline);
        return new CompiledTimeline(timeline, render);
    }
}
