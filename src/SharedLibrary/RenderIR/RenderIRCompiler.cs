using Microsoft.Extensions.Configuration;
using System.Globalization;
using SharedLibrary.Models.World;

namespace SharedLibrary.RenderIR;

public interface IRenderIRCompiler
{
    SharedLibrary.Models.World.RenderIR Compile(WorldState world, TimelineLayer timeline);
}

/// <summary>
/// Deterministic <see cref="TimelineLayer"/> → <see cref="SharedLibrary.Models.World.RenderIR"/> compiler.
/// Inputs are deduplicated by ContentHash so the downstream renderer loads each
/// media file exactly once even when shared across many tracks.
///
/// CL.7 — moved from <c>TimelineService/Services/RenderIRCompiler.cs</c> to
/// <c>SharedLibrary/RenderIR/</c> so VideoLabService (VL.0) can also build a
/// RenderIR diff / incremental re-render against the same compiler. Per §2.3
/// SharedLibrary may host this implementation because it is a pure
/// deterministic transform with no I/O and no service-specific state — it is
/// a contract-shaped utility, not a microservice behaviour.
/// </summary>
public sealed class DefaultRenderIRCompiler : IRenderIRCompiler
{
    private readonly IConfiguration _config;
    public DefaultRenderIRCompiler(IConfiguration config) => _config = config;

    public SharedLibrary.Models.World.RenderIR Compile(WorldState world, TimelineLayer timeline)
    {
        var assets = world.Assets?.Resolved ?? Array.Empty<AssetResolution>();

        // 1. Dedup inputs by ContentHash.
        var hashToInput = new Dictionary<string, RenderInput>(StringComparer.Ordinal);
        foreach (var a in assets.OrderBy(a => a.ContentHash, StringComparer.Ordinal))
        {
            if (!hashToInput.ContainsKey(a.ContentHash))
            {
                hashToInput[a.ContentHash] = new RenderInput(
                    Id: $"in_{hashToInput.Count:D4}",
                    Kind: KindFor(a.Path),
                    Path: a.Path,
                    ContentHash: a.ContentHash);
            }
        }
        var assetIdToInputId = assets.ToDictionary(
            a => a.AssetId,
            a => hashToInput[a.ContentHash].Id);

        // 2. Layers — one per track, ordered by (Lane asc, StartMs asc, AssetId) for determinism.
        var layers = new List<RenderLayer>();
        var orderedTracks = timeline.Tracks
            .OrderBy(t => t.Lane)
            .ThenBy(t => t.StartMs)
            .ThenBy(t => t.AssetId)
            .ToList();

        int order = 0;
        foreach (var t in orderedTracks)
        {
            if (!assetIdToInputId.TryGetValue(t.AssetId, out var inputId))
                continue; // track references a missing asset — skip

            layers.Add(new RenderLayer(
                Order: order++,
                InputId: inputId,
                Params: new Dictionary<string, string>
                {
                    ["lane"]      = t.Lane.ToString(CultureInfo.InvariantCulture),
                    ["startMs"]   = t.StartMs.ToString("F0", CultureInfo.InvariantCulture),
                    ["durMs"]     = t.DurationMs.ToString("F0", CultureInfo.InvariantCulture),
                    ["action"]    = t.Action,
                    ["easing"]    = t.Easing,
                    ["parallax"]  = t.ParallaxFactor.ToString("F2", CultureInfo.InvariantCulture),
                    ["anchor"]    = t.Anchor,
                }));
        }

        // 3. Filters — one per FxLane + a global camera filter synthesising the keyframes.
        var filters = new List<RenderFilter>();
        foreach (var f in timeline.FxLanes.OrderBy(f => f.StartMs).ThenBy(f => f.Kind, StringComparer.Ordinal))
        {
            filters.Add(new RenderFilter(
                Name: $"fx_{f.Kind}",
                Params: new Dictionary<string, string>
                {
                    ["lane"]      = f.Lane.ToString(CultureInfo.InvariantCulture),
                    ["startMs"]   = f.StartMs.ToString("F0", CultureInfo.InvariantCulture),
                    ["durMs"]     = f.DurationMs.ToString("F0", CultureInfo.InvariantCulture),
                    ["intensity"] = f.Intensity.ToString("F2", CultureInfo.InvariantCulture),
                }));
        }

        if (timeline.Cameras.Count > 0)
        {
            // Encode camera keyframes into a compact, deterministic string the renderer can parse.
            // Format: at|panX|panY|zoom|shake;...
            var encoded = string.Join(";", timeline.Cameras
                .OrderBy(c => c.AtMs)
                .Select(c => string.Format(CultureInfo.InvariantCulture,
                    "{0:F0}|{1:F3}|{2:F3}|{3:F3}|{4:F3}",
                    c.AtMs, c.PanX, c.PanY, c.Zoom, c.Shake)));

            filters.Add(new RenderFilter(
                Name: "camera",
                Params: new Dictionary<string, string> { ["keyframes"] = encoded }));
        }

        // 4. Audio graph — classify inputs by track lane.
        var audioLaneByAssetId = timeline.Tracks
            .GroupBy(t => t.AssetId)
            .ToDictionary(g => g.Key, g => g.Min(t => t.Lane));

        var voiceIds = new List<string>();
        var sfxIds   = new List<string>();
        string? musicId = null;

        foreach (var a in assets)
        {
            if (!audioLaneByAssetId.TryGetValue(a.AssetId, out var lane)) continue;
            var inputId = assetIdToInputId[a.AssetId];
            switch (lane)
            {
                case Lanes.Voice: if (!voiceIds.Contains(inputId)) voiceIds.Add(inputId); break;
                case Lanes.Sfx:   if (!sfxIds.Contains(inputId))   sfxIds.Add(inputId);   break;
                case Lanes.Music: musicId ??= inputId; break;
            }
        }

        var audio = new RenderAudioGraph(voiceIds, sfxIds, musicId);

        // 5. Output block — from configuration, with safe defaults.
        var output = new RenderOutput(
            WidthPx:  _config.GetValue("Render:WidthPx",  1920),
            HeightPx: _config.GetValue("Render:HeightPx", 1080),
            Fps:      _config.GetValue("Render:Fps",      30),
            Codec:    _config.GetValue("Render:Codec",    "h264")!,
            Container:_config.GetValue("Render:Container","mp4")!);

        var version = _config.GetValue("Timeline:IRSchemaVersion", "1.0")!;
        return new SharedLibrary.Models.World.RenderIR(
            Version: version,
            Inputs:  hashToInput.Values.OrderBy(i => i.Id, StringComparer.Ordinal).ToList(),
            Layers:  layers,
            Filters: filters,
            Audio:   audio,
            Output:  output);
    }

    private static string KindFor(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".mp4" or ".mov" or ".webm" => "video",
            ".mp3" or ".wav" or ".m4a" or ".ogg" => "audio",
            _ => "image"
        };
    }
}
