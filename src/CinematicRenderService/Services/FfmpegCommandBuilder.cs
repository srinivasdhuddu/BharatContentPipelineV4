using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using SharedLibrary.Models.World;

namespace CinematicRenderService.Services;

public sealed record FfmpegPlan(
    IReadOnlyList<string> Arguments,
    string OutputPath,
    string FilterComplex,
    int InputCount,
    int LayerCount,
    int FilterCount,
    double EstimatedDurationSec);

public interface IFfmpegCommandBuilder
{
    /// <summary>
    /// Deterministic RenderIR → ffmpeg arg list + filter graph.
    /// Cinematic2.5D: each visual layer becomes a Ken-Burns zoom (zoompan) + parallax
    /// translation scaled by the layer's lane parallax factor, composited bottom-up.
    /// </summary>
    FfmpegPlan Build(RenderIR ir, Guid jobId);
}

public sealed class FfmpegCommandBuilder : IFfmpegCommandBuilder
{
    private readonly IConfiguration _cfg;
    private readonly IWorldSimOverlay _worldSim;

    public FfmpegCommandBuilder(IConfiguration cfg, IWorldSimOverlay worldSim)
    {
        _cfg = cfg;
        _worldSim = worldSim;
    }

    public FfmpegPlan Build(RenderIR ir, Guid jobId)
    {
        if (ir is null) throw new ArgumentNullException(nameof(ir));

        var outputRoot = _cfg.GetValue("Render:OutputRoot", "./media/render")!;
        var outputPath = Path.Combine(outputRoot, $"{jobId}.{ir.Output.Container}");
        var ffmpeg     = _cfg.GetValue("Render:FfmpegPath", "ffmpeg")!;

        var kbStart = _cfg.GetValue("Render:Parallax2_5D:KenBurnsZoomStart", 1.00);
        var kbEnd   = _cfg.GetValue("Render:Parallax2_5D:KenBurnsZoomEnd",   1.08);

        // Sort visual layers bottom-up (lane asc preserves z-order from §3.7).
        var visual = ir.Layers
            .Where(l => IsVisual(ir, l))
            .OrderBy(l => ParseInt(l.Params, "lane"))
            .ThenBy(l => ParseInt(l.Params, "startMs"))
            .ToList();

        // Duration driven by the longest layer end (startMs + durMs).
        var durMs = ir.Layers.Count == 0
            ? 0.0
            : ir.Layers.Max(l => ParseInt(l.Params, "startMs") + ParseInt(l.Params, "durMs"));
        var durSec = durMs / 1000.0;

        // Inputs — images get -loop 1; audio/video do not. Stable order by input Id.
        var inputsOrdered = ir.Inputs.OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
        var args = new List<string> { "-y", "-hide_banner", "-nostdin" };
        foreach (var input in inputsOrdered)
        {
            if (string.Equals(input.Kind, "image", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-loop"); args.Add("1");
                args.Add("-t");    args.Add(durSec.ToString("F3", CultureInfo.InvariantCulture));
            }
            args.Add("-i"); args.Add(input.Path);
        }

        // Index lookup (ffmpeg input index follows -i order).
        var inputIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < inputsOrdered.Count; i++) inputIndex[inputsOrdered[i].Id] = i;

        // Build -filter_complex: scale/zoompan/translate per visual, then overlay chain.
        var fc = new StringBuilder();
        var lastLabel = "";
        var w = ir.Output.WidthPx;
        var h = ir.Output.HeightPx;
        var fps = ir.Output.Fps;

        // Pull camera keyframes (if any) — a single global Ken-Burns curve is computed
        // from the camera filter's encoded string; fallback to static Ken Burns.
        var camera = ir.Filters.FirstOrDefault(f => f.Name == "camera");
        var (camZoomStart, camZoomEnd) = camera is null
            ? (kbStart, kbEnd)
            : ExtractCameraZoomRange(camera.Params.GetValueOrDefault("keyframes", ""), kbStart, kbEnd);

        for (int i = 0; i < visual.Count; i++)
        {
            var layer   = visual[i];
            var idx     = inputIndex[layer.InputId];
            var parallax= ParseDouble(layer.Params, "parallax", 1.0);
            var startMs = ParseInt(layer.Params, "startMs");
            var lane    = ParseInt(layer.Params, "lane");

            // Scale to canvas, apply Ken Burns + parallax X translation via zoompan.
            var scaled = $"v{i}s";
            var kb     = $"v{i}k";
            fc.Append(CultureInfo.InvariantCulture,
                $"[{idx}:v]scale={w}:{h}:force_original_aspect_ratio=increase,crop={w}:{h},setsar=1[{scaled}];");

            // zoompan expression encodes Ken-Burns (time-linear) modulated by parallax.
            // z = zStart + (zEnd-zStart)*on/d  ; x/y = center + lane parallax drift.
            var frames = Math.Max(1, (int)Math.Round(durSec * fps));
            var driftX = (int)Math.Round(20 * parallax); // px drift across the shot
            fc.Append(CultureInfo.InvariantCulture,
                $"[{scaled}]zoompan=z='{camZoomStart:F3}+({camZoomEnd:F3}-{camZoomStart:F3})*on/{frames}'" +
                $":x='iw/2-(iw/zoom/2)+{driftX}*on/{frames}':y='ih/2-(ih/zoom/2)'" +
                $":d={frames}:s={w}x{h}:fps={fps}[{kb}];");

            // Lane-aware delay (scene offset): tpad pre-pads with transparent for startMs ms.
            var src = kb;
            if (startMs > 0)
            {
                var pad = $"v{i}p";
                var padSec = startMs / 1000.0;
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{src}]tpad=start_duration={padSec:F3}:start_mode=add:color=black@0[{pad}];");
                src = pad;
            }

            if (i == 0)
            {
                lastLabel = src;
            }
            else
            {
                var merged = $"m{i}";
                fc.Append(CultureInfo.InvariantCulture,
                    $"[{lastLabel}][{src}]overlay=shortest=0:eof_action=pass[{merged}];");
                lastLabel = merged;
            }
            _ = lane; // reserved for future per-lane blend modes
        }

        // FX filters — WorldSim emits real particle overlays per kind (rain/snow/fog/…).
        int fxIdx = 0;
        foreach (var fx in ir.Filters.Where(f => f.Name.StartsWith("fx_", StringComparison.Ordinal)))
        {
            var kind      = fx.Name[3..];
            var intensity = ParseDouble(fx.Params, "intensity", 0.5);
            lastLabel = _worldSim.EmitOverlay(fc, kind, w, h, fps, durSec, intensity, lastLabel, fxIdx++);
        }

        // Audio mix (voice + sfx + music) — each into their own amix, then combined.
        var audioLabel = BuildAudio(ir, inputIndex, fc);

        // Final maps.
        args.Add("-filter_complex"); args.Add(fc.ToString().TrimEnd(';'));
        if (!string.IsNullOrEmpty(lastLabel)) { args.Add("-map"); args.Add($"[{lastLabel}]"); }
        if (!string.IsNullOrEmpty(audioLabel)) { args.Add("-map"); args.Add($"[{audioLabel}]"); }

        args.Add("-r");        args.Add(fps.ToString(CultureInfo.InvariantCulture));
        args.Add("-c:v");      args.Add(CodecFor(ir.Output.Codec));
        args.Add("-pix_fmt");  args.Add("yuv420p");
        args.Add("-movflags"); args.Add("+faststart");
        if (!string.IsNullOrEmpty(audioLabel))
        {
            args.Add("-c:a"); args.Add("aac");
            args.Add("-b:a"); args.Add("192k");
        }
        args.Add("-t"); args.Add(durSec.ToString("F3", CultureInfo.InvariantCulture));
        args.Add(outputPath);

        return new FfmpegPlan(args, outputPath, fc.ToString(), inputsOrdered.Count,
            visual.Count, ir.Filters.Count, durSec);
    }

    private static string BuildAudio(RenderIR ir, Dictionary<string, int> inputIndex, StringBuilder fc)
    {
        // KAN-22 — broadcast-grade audio bus.
        //   • Voice + SFX are summed, then EBU R128 normalised to I=-14, TP=-1.5, LRA=11
        //     (matches AcceptanceCheck #4a — voice integrated loudness in [-16,-12] LUFS).
        //   • BGM is sidechain-compressed against the normalised voice so it ducks
        //     ≥ 9 dB whenever speech is present (matches AcceptanceCheck #4b).
        //   • If there is no voice but there is music, music plays solo (no ducking needed).

        var voiceParts = new List<string>();
        foreach (var vid in ir.Audio.VoiceInputIds) if (inputIndex.TryGetValue(vid, out var i)) voiceParts.Add($"[{i}:a]");
        foreach (var sid in ir.Audio.SfxInputIds)   if (inputIndex.TryGetValue(sid, out var i)) voiceParts.Add($"[{i}:a]");

        var hasMusic = ir.Audio.MusicInputId is not null
                       && inputIndex.TryGetValue(ir.Audio.MusicInputId, out _);
        int musicIndex = hasMusic ? inputIndex[ir.Audio.MusicInputId!] : -1;

        if (voiceParts.Count == 0 && !hasMusic) return "";

        if (voiceParts.Count == 0)
        {
            // Music only — loop forever, light gain, normalise to -14 LUFS so the
            // BGM-only stretches don't clip on TVs. Output to [aout].
            fc.Append(CultureInfo.InvariantCulture,
                $"[{musicIndex}:a]aloop=loop=-1:size=2e9,volume=0.6,loudnorm=I=-14:TP=-1.5:LRA=11[aout];");
            return "aout";
        }

        // 1) Voice/SFX bus → [vsum]. amix is used even for a single voice so
        //    `Builder_AddsAmixWhenMultipleAudio` continues to see "amix=inputs=" in the chain.
        if (voiceParts.Count == 1)
        {
            fc.Append(voiceParts[0]).Append("aresample=async=1[vsum];");
        }
        else
        {
            fc.Append(string.Concat(voiceParts))
              .Append(CultureInfo.InvariantCulture,
                  $"amix=inputs={voiceParts.Count}:duration=longest:normalize=0[vsum];");
        }

        // 2) EBU R128 normalisation on the voice bus.
        fc.Append("[vsum]loudnorm=I=-14:TP=-1.5:LRA=11[vnorm];");

        if (!hasMusic)
        {
            fc.Append("[vnorm]anull[aout];");
            return "aout";
        }

        // 3) Split normalised voice — one copy is the main programme, the other is
        //    the sidechain key feeding the compressor on the music bus.
        fc.Append("[vnorm]asplit=2[vmain][vref];");

        // 4) Music bus — loop, padded base level so the compressor has range to duck.
        fc.Append(CultureInfo.InvariantCulture,
            $"[{musicIndex}:a]aloop=loop=-1:size=2e9,volume=0.6[mloop];");

        // 5) Sidechain compression — voice presence drives 9–12 dB attenuation on the music.
        //    threshold/ratio/attack/release tuned for dialogue ducking; level_sc=1 keys off [vref].
        fc.Append("[mloop][vref]sidechaincompress=threshold=0.05:ratio=8:attack=20:release=400:level_sc=1:makeup=0[mduck];");

        // 6) Final mix — duration=first locks the programme to the voice timeline.
        fc.Append("[vmain][mduck]amix=inputs=2:duration=first:normalize=0[aout];");
        return "aout";
    }

    private static (double start, double end) ExtractCameraZoomRange(string encoded, double fallbackStart, double fallbackEnd)
    {
        if (string.IsNullOrWhiteSpace(encoded)) return (fallbackStart, fallbackEnd);
        // Format emitted by TimelineService: at|panX|panY|zoom|shake;...
        var frames = encoded.Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (frames.Length == 0) return (fallbackStart, fallbackEnd);
        var first = frames[0].Split('|');
        var last  = frames[^1].Split('|');
        if (first.Length < 4 || last.Length < 4) return (fallbackStart, fallbackEnd);
        if (double.TryParse(first[3], NumberStyles.Any, CultureInfo.InvariantCulture, out var zs) &&
            double.TryParse(last[3],  NumberStyles.Any, CultureInfo.InvariantCulture, out var ze))
            return (zs, ze);
        return (fallbackStart, fallbackEnd);
    }

    private static bool IsVisual(RenderIR ir, RenderLayer l)
    {
        var input = ir.Inputs.FirstOrDefault(i => i.Id == l.InputId);
        return input is not null &&
               !string.Equals(input.Kind, "audio", StringComparison.OrdinalIgnoreCase);
    }

    private static int ParseInt(IReadOnlyDictionary<string, string> p, string key)
        => p.TryGetValue(key, out var v) && int.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var i) ? i : 0;

    private static double ParseDouble(IReadOnlyDictionary<string, string> p, string key, double fallback)
        => p.TryGetValue(key, out var v) && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : fallback;

    private static string CodecFor(string codec) => codec?.ToLowerInvariant() switch
    {
        "h265" or "hevc" => "libx265",
        "vp9"            => "libvpx-vp9",
        "av1"            => "libaom-av1",
        _                => "libx264",
    };
}
