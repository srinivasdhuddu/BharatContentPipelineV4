// Cinema OS A.4 (KAN-7) — Real Parallax2.5D engine.
//
// Orchestrates three sidecars to produce real depth-driven multi-plane video:
//   • DepthService    — Depth Anything V2 → 16-bit PNG depth.
//   • LayerSplitService — depth-band split + LaMa inpainting → N RGBA layers.
//   • ParallaxComposer  — Three.js multi-plane render → mp4 via ffmpeg pipe.
//
// Selected by config flag `Parallax2_5D:Engine` ("real" vs "ffmpeg").
// "ffmpeg" is the legacy slideshow engine kept for back-compat; "real" is the
// new default once the three sidecars are running.

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CinematicRenderService.Services;
using CinematicRenderService.Services.LipSync;
using Microsoft.Extensions.Options;
using SharedLibrary.Director;
using SharedLibrary.Enums;
using SharedLibrary.LipSync;
using SharedLibrary.Models.World;
using SharedLibrary.RenderEngines;

namespace CinematicRenderService.Engines;

public sealed class Parallax2_5DOptions
{
    public string Engine { get; set; } = "real";   // "real" | "ffmpeg"
    public string DepthUrl { get; set; } = "http://depthservice:8080";
    public string LayerSplitUrl { get; set; } = "http://layersplitservice:8080";
    public string ComposerUrl { get; set; } = "http://parallaxcomposer:8080";
    public int NumLayers { get; set; } = 3;
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    public int Fps { get; set; } = 24;
    public string DefaultCameraKind { get; set; } = "pushIn";
    public double DefaultCameraAmount { get; set; } = 0.4;
}

public sealed class RealParallax2_5DEngine : IRenderEngine
{
    public const string DepthClient = "Parallax2_5D.Depth";
    public const string LayerSplitClient = "Parallax2_5D.LayerSplit";
    public const string ComposerClient = "Parallax2_5D.Composer";

    private readonly IHttpClientFactory _http;
    private readonly Parallax2_5DOptions _opts;
    private readonly ILipSyncClient _lipSync;
    private readonly ILogger<RealParallax2_5DEngine> _log;

    public RealParallax2_5DEngine(
        IHttpClientFactory http,
        IOptions<Parallax2_5DOptions> opts,
        ILipSyncClient lipSync,
        ILogger<RealParallax2_5DEngine> log)
    {
        _http    = http;
        _opts    = opts.Value;
        _lipSync = lipSync;
        _log     = log;
    }

    public string EngineId => "parallax-2_5d-real-v1";
    public RenderMode Mode => RenderMode.Parallax2_5D;

    public RenderEngineCapabilities Capabilities { get; } = new(
        SupportsParallax:     true,
        Supports3DCharacters: false,
        SupportsCameraMoves:  true,
        SupportsLipSync:      true,   // BCOS-D7: wired via RealParallaxLipSyncPolicy + ILipSyncClient.
        MaxScenesPerJob:      12,
        CostPerMinuteUsd:     0.0m);   // self-hosted: no paid API.

    public Task<RenderEstimate> EstimateAsync(RenderPlan plan, CancellationToken ct)
        => Task.FromResult(new RenderEstimate(
            Duration: TimeSpan.FromMinutes(8),
            CostUsd: 0.0m,
            Confidence: 0.75f));

    public async Task<RenderResult> RenderAsync(RenderPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // 1. Resolve the source matte image.
        var ir = Parallax2_5DEngine.LoadIr(plan.RenderIrPath);
        var matte = ResolveMattePath(ir, plan)
            ?? throw new InvalidOperationException(
                $"RealParallax2_5DEngine: no source matte image found in IR for job {plan.JobId} scene {plan.SceneNumber}.");
        if (!File.Exists(matte))
            throw new FileNotFoundException($"Matte not on disk: {matte}", matte);
        var matteBytes = await File.ReadAllBytesAsync(matte, ct).ConfigureAwait(false);

        // 2. Layer split (the service calls Depth internally if needed).
        var layers = await CallLayerSplitAsync(matteBytes, _opts.NumLayers, ct).ConfigureAwait(false);
        _log.LogInformation("Parallax2_5D real: split {Matte} into {N} layers.",
            Path.GetFileName(matte), layers.Length);

        // 3. Compose to mp4.
        var sceneSeconds = ResolveDurationSeconds(ir, plan);
        var camera = ResolveCamera(ir, plan);
        var mp4 = await CallComposerAsync(layers, sceneSeconds, camera, ct).ConfigureAwait(false);

        Directory.CreateDirectory(Path.GetDirectoryName(plan.OutputMp4Path)!);
        await File.WriteAllBytesAsync(plan.OutputMp4Path, mp4, ct).ConfigureAwait(false);
        sw.Stop();

        // BCOS-D7: RealParallaxLipSyncPolicy gate → emit lip-sync receipt sidecar.
        // Receipt is always written (Apply/Skip/Refuse) so the policy outcome is
        // the single source of truth. Apply also writes a visemes sidecar.
        await EmitLipSyncSidecarsAsync(ir, plan, ct).ConfigureAwait(false);

        return new RenderResult(
            JobId: plan.JobId,
            SceneNumber: plan.SceneNumber,
            OutputMp4Path: plan.OutputMp4Path,
            ActualDuration: sw.Elapsed,
            ActualCostUsd: 0.0m,
            ProducedByEngineId: EngineId);
    }

    // ── Layer-split call ────────────────────────────────────────────────────
    private async Task<JsonObject[]> CallLayerSplitAsync(byte[] image, int numLayers, CancellationToken ct)
    {
        var client = _http.CreateClient(LayerSplitClient);
        using var form = new MultipartFormDataContent();
        var imgPart = new ByteArrayContent(image);
        imgPart.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(imgPart, "image", "matte.png");
        form.Add(new StringContent(numLayers.ToString()), "numLayers");
        using var resp = await client.PostAsync("/split/json", form, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var msg = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"LayerSplitService /split/json {(int)resp.StatusCode}: {msg}");
        }
        await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var doc = await JsonNode.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
        var arr = doc?["layers"]?.AsArray()
            ?? throw new InvalidOperationException("LayerSplitService returned no layers.");
        return arr.Select(n => (JsonObject)n!.DeepClone()).ToArray();
    }

    // ── Composer call ───────────────────────────────────────────────────────
    private async Task<byte[]> CallComposerAsync(JsonObject[] layers, double seconds, JsonObject camera, CancellationToken ct)
    {
        var client = _http.CreateClient(ComposerClient);
        var body = new JsonObject
        {
            ["width"] = _opts.Width,
            ["height"] = _opts.Height,
            ["fps"] = _opts.Fps,
            ["durationSec"] = seconds,
            ["camera"] = camera,
            ["layers"] = new JsonArray(layers.Cast<JsonNode>().Select(n => n.DeepClone()).ToArray())
        };
        using var resp = await client.PostAsJsonAsync("/compose", body, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var msg = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new InvalidOperationException(
                $"ParallaxComposer /compose {(int)resp.StatusCode}: {msg}");
        }
        return await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    // ── IR helpers ──────────────────────────────────────────────────────────
    private static string? ResolveMattePath(RenderIR ir, RenderPlan plan)
    {
        // RenderIR carries scenes -> background asset. Try a few standard
        // locations without coupling to evolving schemas.
        try
        {
            var json = JsonSerializer.Serialize(ir);
            using var doc = JsonDocument.Parse(json);
            if (TryFindString(doc.RootElement, ["matte", "matteImagePath"], out var v)) return v;
            if (TryFindString(doc.RootElement, ["background", "imagePath"], out v)) return v;
            if (TryFindString(doc.RootElement, ["scenes", "0", "backgroundImagePath"], out v)) return v;
            if (TryFindString(doc.RootElement, ["scenes", "0", "image", "localPath"], out v)) return v;
            if (TryFindString(doc.RootElement, ["scenes", "0", "matteImagePath"], out v)) return v;
        }
        catch (Exception) { /* fall through */ }
        return null;
    }

    private static double ResolveDurationSeconds(RenderIR ir, RenderPlan plan)
    {
        try
        {
            var json = JsonSerializer.Serialize(ir);
            using var doc = JsonDocument.Parse(json);
            if (TryFindDouble(doc.RootElement, ["scenes", "0", "durationSec"], out var v)) return v;
            if (TryFindDouble(doc.RootElement, ["durationSec"], out v)) return v;
        }
        catch (Exception) { /* fall through */ }
        return 5.0;
    }

    private JsonObject ResolveCamera(RenderIR ir, RenderPlan plan)
    {
        var cam = new JsonObject
        {
            ["kind"]   = _opts.DefaultCameraKind,
            ["amount"] = _opts.DefaultCameraAmount
        };
        try
        {
            var json = JsonSerializer.Serialize(ir);
            using var doc = JsonDocument.Parse(json);
            if (TryFindString(doc.RootElement, ["scenes", "0", "cameraMove"], out var k) && !string.IsNullOrWhiteSpace(k))
                cam["kind"] = k;
        }
        catch (Exception) { /* keep defaults */ }
        return cam;
    }

    private static bool TryFindString(JsonElement root, string[] path, out string value)
    {
        value = "";
        var cur = root;
        foreach (var seg in path)
        {
            if (cur.ValueKind == JsonValueKind.Array && int.TryParse(seg, out var idx))
            {
                if (idx < 0 || idx >= cur.GetArrayLength()) return false;
                cur = cur[idx];
                continue;
            }
            if (cur.ValueKind != JsonValueKind.Object || !cur.TryGetProperty(seg, out var next))
                return false;
            cur = next;
        }
        if (cur.ValueKind != JsonValueKind.String) return false;
        value = cur.GetString() ?? "";
        return !string.IsNullOrWhiteSpace(value);
    }

    private static bool TryFindDouble(JsonElement root, string[] path, out double value)
    {
        value = 0;
        var cur = root;
        foreach (var seg in path)
        {
            if (cur.ValueKind == JsonValueKind.Array && int.TryParse(seg, out var idx))
            {
                if (idx < 0 || idx >= cur.GetArrayLength()) return false;
                cur = cur[idx];
                continue;
            }
            if (cur.ValueKind != JsonValueKind.Object || !cur.TryGetProperty(seg, out var next))
                return false;
            cur = next;
        }
        return cur.ValueKind == JsonValueKind.Number && cur.TryGetDouble(out value);
    }

    // ── BCOS-D7: lip-sync sidecar emission ──────────────────────────────────
    // Walks RealParallaxLipSyncPolicy → writes <mp4>.lipsync.json receipt.
    // On Decision = Apply, also writes <mp4>.visemes.json with VisemesResponse.
    private async Task EmitLipSyncSidecarsAsync(RenderIR ir, RenderPlan plan, CancellationToken ct)
    {
        var matte = ResolveMattePath(ir, plan);
        var audio = ResolveVoiceAudioPath(ir);
        var clientHealthy = await _lipSync.IsHealthyAsync(ct).ConfigureAwait(false);

        var shotId = plan.SceneNumber is int n
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"job-{plan.JobId:D}-scene-{n}")
            : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"job-{plan.JobId:D}");

        var input = new LipSyncPolicyInput(
            VoicePresent:         !string.IsNullOrWhiteSpace(audio),
            CharacterPresent:     !string.IsNullOrWhiteSpace(matte),
            LipSyncClientHealthy: clientHealthy,
            ShotId:               shotId);

        var outcome = RealParallaxLipSyncPolicy.Decide(input);

        var receiptPath = plan.OutputMp4Path + ".lipsync.json";
        var receipt = new JsonObject
        {
            ["decision"] = outcome.Decision.ToString(),
            ["reason"]   = outcome.Reason,
            ["shotId"]   = shotId,
            ["voicePresent"]         = input.VoicePresent,
            ["characterPresent"]     = input.CharacterPresent,
            ["lipSyncClientHealthy"] = input.LipSyncClientHealthy
        };
        await File.WriteAllTextAsync(receiptPath, receipt.ToJsonString(), ct).ConfigureAwait(false);

        if (outcome.Decision == LipSyncDecision.Refuse)
        {
            // Fail loudly. Base mp4 is on disk; lip-sync refusal is visible via
            // the receipt + an error log line. No silent false-flag.
            _log.LogError("LipSync REFUSE for {Shot}: {Reason}", shotId, outcome.Reason);
            return;
        }

        if (outcome.Decision != LipSyncDecision.Apply)
        {
            _log.LogInformation("LipSync {Decision} for {Shot}: {Reason}",
                outcome.Decision, shotId, outcome.Reason);
            return;
        }

        try
        {
            var visemes = await _lipSync.GetVisemesAsync(
                new VisemesRequest(AudioPath: audio!),
                ct).ConfigureAwait(false);
            var visemesPath = plan.OutputMp4Path + ".visemes.json";
            var json = JsonSerializer.Serialize(visemes,
                new JsonSerializerOptions { WriteIndented = false });
            await File.WriteAllTextAsync(visemesPath, json, ct).ConfigureAwait(false);
            _log.LogInformation("LipSync APPLY for {Shot}: wrote {N} visemes to {Path}",
                shotId, visemes.Visemes.Count, visemesPath);
        }
        catch (Exception ex)
        {
            // Live client may have transient failures after a healthy probe.
            // Convert to loud refusal in the receipt; do not swallow.
            _log.LogError(ex, "LipSync GetVisemes failed for {Shot} after Apply verdict; receipt downgraded.",
                shotId);
            var downgraded = new JsonObject
            {
                ["decision"] = LipSyncDecision.Refuse.ToString(),
                ["reason"]   = "VL.cog.dir.lipsync.realparallax|refuse:visemes-call-failed:" + shotId,
                ["shotId"]   = shotId,
                ["originalDecision"] = outcome.Decision.ToString(),
                ["error"]    = ex.Message
            };
            await File.WriteAllTextAsync(receiptPath, downgraded.ToJsonString(), ct).ConfigureAwait(false);
        }
    }

    private static string? ResolveVoiceAudioPath(RenderIR ir)
    {
        if (ir.Audio is null) return null;
        if (ir.Audio.VoiceInputIds is null || ir.Audio.VoiceInputIds.Count == 0) return null;
        var firstId = ir.Audio.VoiceInputIds[0];
        var input = ir.Inputs.FirstOrDefault(i => string.Equals(i.Id, firstId, StringComparison.Ordinal));
        return string.IsNullOrWhiteSpace(input?.Path) ? null : input.Path;
    }
}
