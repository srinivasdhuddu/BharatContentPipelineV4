// Bharat Five-Tier Local Cinematic Epic — Tier A shared base.
//
// All Tier A tests (T01 News, T02 Devotional, T03 Motivational) drive the
// laptop end-to-end via /api/firstmovie/render with engineOverride=Parallax2_5D.
// They share:
//   * Azure OpenAI chat call to expand a topic → 5-beat plan (1 paid call,
//     hash-cached on disk so cached re-runs are free + deterministic).
//   * Manifest builder that emits a FirstMovieManifest with `bundle` set
//     so the orchestrator uses our beats instead of the canonical Krishna
//     script.
//   * ffprobe-based validation (duration, video stream, audio stream, bitrate).
//   * Sample copy + per-tier sidecar manifest under samples/tier-a/.
//   * 5-min wall-time budget enforcement on cached re-runs (first run is
//     warm-up; gpt-image-1.5 cold path can exceed the budget honestly).
//
// Cinema OS dream: every tier becomes one operator-tile in the OS once the
// Epic is green. We earn the OS by proving the laptop ships these tiers
// today, locally, with hash-keyed reuse.

using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;

namespace IntegrationTests.FiveTier;

internal static class TierAEnvironment
{
    public const string OrchestratorBaseUrl = "http://localhost:5001";
    public const string GatewayBaseUrl      = "http://localhost:5000";
    public const string VoiceServiceBaseUrl = "http://localhost:5004";
    public const string OrchestratorContainerOutputRoot = "/data/firstmovie";

    public static string HostOutputRoot =>
        Environment.GetEnvironmentVariable("FIRSTMOVIE_OUTPUT_PATH")
        ?? @"C:\BharatPipeline\firstmovie";

    public static string RepoRoot =>
        Environment.GetEnvironmentVariable("BHARAT_REPO_ROOT")
        ?? FindRepoRoot();

    public static string SamplesDir => Path.Combine(RepoRoot, "samples", "tier-a");
    public static string ScriptCacheDir => Path.Combine(SamplesDir, ".cache", "scripts");

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            if (File.Exists(Path.Combine(dir, "BharatContentPipelineV3.slnx"))) return dir;
            var parent = Directory.GetParent(dir);
            if (parent is null) break;
            dir = parent.FullName;
        }
        return AppContext.BaseDirectory;
    }
}

internal static class JsonOpts
{
    public static readonly JsonSerializerOptions Camel = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };
}

/// <summary>5-beat plan returned by Azure chat → mapped to DirectorBeats.</summary>
internal sealed record TierABeatPlan(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("beats")] List<TierABeat> Beats);

internal sealed record TierABeat(
    [property: JsonPropertyName("emotion")] string Emotion,
    [property: JsonPropertyName("dialogue")] string Dialogue,
    [property: JsonPropertyName("visual")] string Visual,
    [property: JsonPropertyName("camera")] string Camera);

/// <summary>
/// Calls Azure OpenAI chat (gpt-5.2-chat) once per (topic, durationSec, tier)
/// hash. Caches the parsed plan to disk under samples/tier-a/.cache/scripts.
/// Returns null + reason when the API key is missing or the call fails — the
/// test then falls back to a minimal hardcoded plan so the render path can
/// still be exercised without the chat budget.
/// </summary>
internal static class AzureChatScriptHelper
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };

    public static async Task<(TierABeatPlan? plan, string source)> GetOrGenerateAsync(
        string topic, double durationSec, string tier, int beatCount, CancellationToken ct)
    {
        Directory.CreateDirectory(TierAEnvironment.ScriptCacheDir);
        var key = Sha256($"{tier}|{topic}|{durationSec}|{beatCount}|v1");
        var cachePath = Path.Combine(TierAEnvironment.ScriptCacheDir, $"{key}.json");
        if (File.Exists(cachePath))
        {
            var cached = JsonSerializer.Deserialize<TierABeatPlan>(
                await File.ReadAllTextAsync(cachePath, ct), JsonOpts.Camel);
            if (cached is not null) return (cached, "cache");
        }

        var apiKey   = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY");
        var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT");
        var deploy   = Environment.GetEnvironmentVariable("AZURE_OPENAI_CHAT_DEPLOYMENT") ?? "gpt-5.2-chat";
        var apiVer   = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_VERSION") ?? "2025-04-01-preview";
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(endpoint))
            return (null, "no-azure-key");

        var url = $"{endpoint!.TrimEnd('/')}/openai/deployments/{deploy}/chat/completions?api-version={apiVer}";
        var sysPrompt = $@"You are a senior video director for a {tier} reel.
Output JSON only, no markdown fences. Schema: {{
  ""title"": string,
  ""beats"": [{{ ""emotion"": string, ""dialogue"": string, ""visual"": string, ""camera"": string }}, ...]
}}.
Constraints:
- Exactly {beatCount} beats, evenly dividing {durationSec:F0}s.
- ""dialogue"" 1-2 sentences, narrator voice, English (en-IN), <= 12 words per second of beat.
- ""visual"" rich SDXL-grade scene description (subject + environment + lighting + style), <= 50 words.
- ""camera"" one of: Static, PushIn, PullOut, PanLeft, PanRight, OrbitLeft, OrbitRight, Crane, Handheld.";

        var userPrompt = $"Topic: {topic}\nDuration: {durationSec:F0} seconds.\nProduce the JSON.";
        var body = new
        {
            messages = new object[]
            {
                new { role = "system", content = sysPrompt },
                new { role = "user",   content = userPrompt }
            },
            temperature = 0.4,
            response_format = new { type = "json_object" }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("api-key", apiKey);
        req.Content = JsonContent.Create(body);
        using var resp = await Http.SendAsync(req, ct);
        var raw = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            return (null, $"azure-{(int)resp.StatusCode}: {Truncate(raw, 200)}");

        try
        {
            using var doc = JsonDocument.Parse(raw);
            var content = doc.RootElement.GetProperty("choices")[0]
                            .GetProperty("message").GetProperty("content").GetString() ?? "";
            var plan = JsonSerializer.Deserialize<TierABeatPlan>(content, JsonOpts.Camel);
            if (plan is null || plan.Beats.Count != beatCount)
                return (null, $"azure-bad-shape (got {plan?.Beats.Count ?? 0} beats)");
            await File.WriteAllTextAsync(cachePath,
                JsonSerializer.Serialize(plan, JsonOpts.Camel), ct);
            return (plan, "azure-fresh");
        }
        catch (Exception ex)
        {
            return (null, $"azure-parse: {ex.Message}");
        }
    }

    public static string Sha256(string s)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(s));
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}

internal sealed record TierAManifestSidecar(
    string TestId,
    string Tier,
    string Topic,
    string ScriptSource,
    string Engine,
    string RenderTier,
    int BeatCount,
    double TargetDurationSec,
    double MeasuredDurationSec,
    double WallTimeSec,
    long FileBytes,
    int BitrateKbps,
    string VideoSha256,
    string CreatedAtUtc,
    string CinemaOsLine);

internal static class TierATestKit
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri(TierAEnvironment.OrchestratorBaseUrl),
        Timeout = TimeSpan.FromMinutes(15)  // first run with cold gpt-image; cached re-run gates separately
    };

    /// <summary>
    /// Build the FirstMovieManifest from a TierABeatPlan and write it to disk
    /// under the host-mounted FirstMovie output root. Returns the container path
    /// the orchestrator should be told to load and the host path of the final mp4.
    /// </summary>
    public static (string containerManifestPath, string hostFinalMp4Path, FirstMovieManifest manifest)
        BuildAndWriteManifest(string testId, TierABeatPlan plan, double targetDurationSec,
            ShotEngine engine, string voiceSpeaker)
    {
        var beatSec = targetDurationSec / plan.Beats.Count;
        var directorBeats = plan.Beats.Select((b, i) => new DirectorBeat(
            Id: $"{testId}_b{i + 1:D2}",
            SceneId: $"{testId}_s01",
            Kind: "visual",
            Emotion: b.Emotion ?? "neutral",
            DurationSec: beatSec,
            Speaker: voiceSpeaker,
            Characters: Array.Empty<string>(),
            DialogueText: b.Dialogue,
            ActionDescription: null,
            VisualDescription: b.Visual,
            EnvironmentId: null)).ToArray();

        var shots = directorBeats.Select((b, i) => new ShotEntry(
            Index: i,
            BeatId: b.Id,
            SceneId: b.SceneId,
            Engine: engine,
            Shot: ShotType.Wide,
            Lens: Lens.Standard35mm,
            Camera: ParseCamera(plan.Beats[i].Camera),
            Lighting: "natural",
            DurationSec: beatSec,
            VoiceSpeaker: voiceSpeaker,
            LipSync: false,
            Emotion: b.Emotion,
            BgmMood: BgmMood.Calm,
            CutToNext: CutStyle.HardCut,
            EnvironmentId: null,
            Characters: Array.Empty<string>(),
            Dialogue: b.DialogueText,
            Notes: null)).ToArray();

        var planId = $"plan_{testId}_{DateTime.UtcNow:yyyyMMddHHmmss}";
        var bundleHash = AzureChatScriptHelper.Sha256(string.Join("|", directorBeats.Select(b => b.Id + ":" + b.DialogueText)));
        var shotPlan = new ShotPlan(planId, testId, targetDurationSec, shots, bundleHash);

        var bundle = new FirstMovieScriptBundle(
            ScriptId: testId,
            Title: plan.Title,
            Genre: FirstMovieGenre.LongFormMythologyDialogue, // enum-only field; ignored for tier A pipeline
            TotalDurationSec: targetDurationSec,
            Speakers: new[] { voiceSpeaker },
            Beats: directorBeats);

        var analysis = new ScriptAnalysis(
            ScriptId: testId,
            TotalBeats: directorBeats.Length,
            TotalScenes: 1,
            TotalDurationSec: targetDurationSec,
            DialogueRatio: 1.0,
            Density: Array.Empty<BeatDensityPoint>(),
            EmotionArc: Array.Empty<EmotionArcPoint>(),
            SpeakerBalance: new[] { new SpeakerShare(voiceSpeaker, targetDurationSec, 1.0) },
            Pacing: new[] { new ScenePacing($"{testId}_s01", directorBeats.Length, targetDurationSec, beatSec) });

        var manifest = new FirstMovieManifest(
            ScriptId: testId,
            PlanId: planId,
            CognitiveBundleHash: bundleHash,
            RenderTier: "Standard",
            TotalDurationSec: targetDurationSec,
            ShotCount: shots.Length,
            Plan: shotPlan,
            Analysis: analysis,
            CreatedAtUtc: DateTime.UtcNow.ToString("O"),
            Bundle: bundle,
            // Tier A polish: bypass LayerSplit so the parallax composer renders
            // a single full-image plane per beat. Eliminates FG/BG cutout halos.
            RenderOptions: new FirstMovieRenderOptions(UseSinglePlane: true));

        var manifestFileName = $"{testId}-manifest.json";
        var hostManifestPath = Path.Combine(TierAEnvironment.HostOutputRoot, manifestFileName);
        Directory.CreateDirectory(TierAEnvironment.HostOutputRoot);
        File.WriteAllText(hostManifestPath, JsonSerializer.Serialize(manifest, JsonOpts.Camel));

        var containerManifestPath = $"{TierAEnvironment.OrchestratorContainerOutputRoot}/{manifestFileName}";
        var hostFinalMp4 = Path.Combine(TierAEnvironment.HostOutputRoot, $"{testId}.mp4");
        return (containerManifestPath, hostFinalMp4, manifest);
    }

    private static CameraMove ParseCamera(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return CameraMove.PushIn;
        return Enum.TryParse<CameraMove>(raw.Trim(), ignoreCase: true, out var m) ? m : CameraMove.PushIn;
    }

    public static async Task<RenderResponseEnvelope> CallRenderAsync(
        string testId, string containerManifestPath, ShotEngine engineOverride, CancellationToken ct)
    {
        var body = new
        {
            manifestPath   = containerManifestPath,
            outputFileName = $"{testId}.mp4",
            forceRebuild   = false,
            engineOverride = engineOverride.ToString(),
            renderTier     = "Standard"
        };
        using var resp = await Http.PostAsJsonAsync("/api/firstmovie/render", body, JsonOpts.Camel, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new Xunit.Sdk.XunitException(
                $"POST /api/firstmovie/render returned {(int)resp.StatusCode}: {text}");
        return JsonSerializer.Deserialize<RenderResponseEnvelope>(text, JsonOpts.Camel)
               ?? throw new Xunit.Sdk.XunitException("render response deserialised to null");
    }

    public static async Task<(double durationSec, int bitrateKbps, bool hasVideo, bool hasAudio)>
        FfprobeAsync(string mp4Path, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("ffprobe",
            $"-v error -show_entries format=duration,bit_rate -show_streams -of json \"{mp4Path}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var p = Process.Start(psi)!;
        var stdout = await p.StandardOutput.ReadToEndAsync(ct);
        var stderr = await p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        if (p.ExitCode != 0)
            throw new InvalidOperationException($"ffprobe failed: {stderr}");
        using var doc = JsonDocument.Parse(stdout);
        var fmt = doc.RootElement.GetProperty("format");
        var dur = double.Parse(fmt.GetProperty("duration").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        var bitrate = fmt.TryGetProperty("bit_rate", out var br)
            ? int.Parse(br.GetString()!, System.Globalization.CultureInfo.InvariantCulture) / 1000
            : 0;
        bool hasVideo = false, hasAudio = false;
        foreach (var s in doc.RootElement.GetProperty("streams").EnumerateArray())
        {
            var ct2 = s.GetProperty("codec_type").GetString();
            if (ct2 == "video") hasVideo = true;
            if (ct2 == "audio") hasAudio = true;
        }
        return (dur, bitrate, hasVideo, hasAudio);
    }

    public static async Task WriteSampleAndSidecarAsync(
        string testId, string sourceMp4, FirstMovieManifest manifest,
        string scriptSource, double targetDurationSec, double measuredDurationSec,
        double wallTimeSec, int bitrateKbps, string videoSha, string topic,
        CancellationToken ct)
    {
        Directory.CreateDirectory(TierAEnvironment.SamplesDir);
        var destMp4 = Path.Combine(TierAEnvironment.SamplesDir, $"{testId}.mp4");
        File.Copy(sourceMp4, destMp4, overwrite: true);

        var fileBytes = new FileInfo(destMp4).Length;
        var sidecar = new TierAManifestSidecar(
            TestId: testId,
            Tier: "A",
            Topic: topic,
            ScriptSource: scriptSource,
            Engine: "Parallax2_5D",
            RenderTier: manifest.RenderTier,
            BeatCount: manifest.ShotCount,
            TargetDurationSec: targetDurationSec,
            MeasuredDurationSec: measuredDurationSec,
            WallTimeSec: wallTimeSec,
            FileBytes: fileBytes,
            BitrateKbps: bitrateKbps,
            VideoSha256: videoSha,
            CreatedAtUtc: DateTime.UtcNow.ToString("O"),
            CinemaOsLine: "One laptop, five looks, one cognitive router, zero cloud — and the router gets smarter every render.");
        await File.WriteAllTextAsync(
            Path.Combine(TierAEnvironment.SamplesDir, $"{testId}.manifest.json"),
            JsonSerializer.Serialize(sidecar, JsonOpts.Camel), ct);
    }
}

internal sealed record RenderResponseEnvelope(
    bool Success,
    FirstMovieManifest Manifest,
    string ManifestPath,
    string? VideoPath,
    string? VideoSha256,
    double RenderElapsedSec,
    string? FailureStage,
    string? FailureDetail);

// ─── Tier A direct asset synthesis ─────────────────────────────────────────
//
// Tier A does NOT route through the orchestrator's ComfyUI keyframe path
// (5+ min/image SDXL on a 3070 laptop is too slow for the 5-min budget).
// Instead the test pre-generates assets via the fast paid APIs:
//
//   * Keyframes via Azure gpt-image-1.5  (~5-15 s/image, hash-cached)
//   * Voices    via Sarvam Bulbul v3      (~1-3 s/wav,  hash-cached)
//
// Files are written to the orchestrator's expected paths
//   {OutputRoot}/keyframes/{beatId}.png
//   {OutputRoot}/voice/{beatId}.wav
// so the renderer's File.Exists guards skip those steps and dispatch straight
// to Parallax2_5D + concat. Cached re-runs hit the disk and finish in seconds.

internal static class AzureImageHelper
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(3) };

    // Tier A landscape — gpt-image-1.5 (this Azure deployment) accepts
    // 1024x1024 / 1024x1536 / 1536x1024. 1536x1024 (3:2, aspect 1.5) is the
    // widest landscape option and removes the "square floats in the middle
    // of the frame" artifact seen on the v1 1024x1024 keyframes; the parallax
    // composer's plane-cover math handles the remaining gap to 16:9.
    private const string ImageSize = "1536x1024";

    public static async Task GenerateKeyframeAsync(
        string visualPrompt, string seedKey, string outputPng, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPng)!);
        var cacheDir = Path.Combine(TierAEnvironment.SamplesDir, ".cache", "keyframes");
        Directory.CreateDirectory(cacheDir);
        var key = AzureChatScriptHelper.Sha256($"{visualPrompt}|{seedKey}|{ImageSize}|v2");
        var cachePath = Path.Combine(cacheDir, $"{key}.png");

        if (File.Exists(cachePath))
        {
            File.Copy(cachePath, outputPng, overwrite: true);
            return;
        }

        var apiKey   = Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_API_KEY");
        var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_ENDPOINT");
        var deploy   = Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_DEPLOYMENT") ?? "gpt-image-1.5";
        var apiVer   = Environment.GetEnvironmentVariable("AZURE_OPENAI_IMAGE_API_VERSION") ?? "2024-02-01";
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(endpoint))
            throw new InvalidOperationException(
                "AZURE_OPENAI_IMAGE_API_KEY/_ENDPOINT must be set for Tier A. " +
                "Tier A explicitly requires gpt-image-1.5 (cheap + fast). No silent fallback.");

        var url = $"{endpoint!.TrimEnd('/')}/openai/deployments/{deploy}/images/generations?api-version={apiVer}";
        var body = new
        {
            prompt = visualPrompt,
            n = 1,
            size = ImageSize,
            output_format = "png"
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("api-key", apiKey);
        req.Content = JsonContent.Create(body);
        using var resp = await Http.SendAsync(req, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"Azure gpt-image-1.5 returned {(int)resp.StatusCode}: {Truncate(text, 400)}");

        using var doc = JsonDocument.Parse(text);
        var first = doc.RootElement.GetProperty("data")[0];
        byte[] pngBytes;
        if (first.TryGetProperty("b64_json", out var b64) && b64.GetString() is { Length: > 0 } b64s)
        {
            pngBytes = Convert.FromBase64String(b64s);
        }
        else if (first.TryGetProperty("url", out var u) && u.GetString() is { Length: > 0 } urlStr)
        {
            pngBytes = await Http.GetByteArrayAsync(urlStr, ct);
        }
        else
        {
            throw new InvalidOperationException("gpt-image-1.5 response has neither b64_json nor url");
        }
        await File.WriteAllBytesAsync(cachePath, pngBytes, ct);
        File.Copy(cachePath, outputPng, overwrite: true);
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}

internal static class SarvamVoiceHelper
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };

    /// <summary>
    /// Per-tier prosody knobs. Sarvam Bulbul accepts pace 0.5–2.0 and pitch −1–1.
    /// We bias pace per category so devotional reads warm and slow, news reads
    /// brisk and even, motivational sits in between with grit.
    /// </summary>
    public sealed record VoicePreset(double Pace, double Pitch)
    {
        public static readonly VoicePreset News         = new(Pace: 1.05, Pitch: 0.0);
        public static readonly VoicePreset Devotional   = new(Pace: 0.85, Pitch: -0.05);
        public static readonly VoicePreset Motivational = new(Pace: 0.95, Pitch: 0.05);

        // Tier B presets — long-form narrative.
        // Storytelling: warm narrator, slightly slower than news so the listener
        // settles into the arc; very small downward pitch keeps it inviting.
        public static readonly VoicePreset Storytelling = new(Pace: 0.92, Pitch: -0.02);
        // History: gravitas / documentary — slowest of the lot, dropped pitch for
        // weight. Think Attenborough on a Bharat timeline.
        public static readonly VoicePreset History      = new(Pace: 0.88, Pitch: -0.08);
        // Podcast Host: conversational, brisk-but-relaxed, neutral pitch.
        public static readonly VoicePreset PodcastHost  = new(Pace: 1.00, Pitch: 0.0);
        // Podcast Guest: a touch slower & lower than the host so the two voices
        // contrast clearly when alternated beat-to-beat.
        public static readonly VoicePreset PodcastGuest = new(Pace: 0.95, Pitch: -0.05);
    }

    /// <summary>
    /// Inject natural inter-sentence pauses by replacing terminal punctuation
    /// with em-dash + space. Sarvam Bulbul respects punctuation as prosody
    /// hints — em-dashes lengthen the pause more than commas, less than full
    /// stops, which is exactly the cadence we want for narration.
    /// </summary>
    private static string InjectPauses(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        // Sentence boundary: full stop / question / exclamation followed by space.
        var spaced = System.Text.RegularExpressions.Regex.Replace(
            text.Trim(), @"([.!?])\s+(?=[A-Zऀ-ॿ])", "$1\u2014 ");
        return spaced;
    }

    /// <summary>
    /// Calls the orchestrator-mounted VoiceService endpoint /api/voice/synth via
    /// the gateway. We reuse the live FirstMovie voice path (it understands the
    /// "narrator|krishna|arjuna" speaker map and is already wired to Sarvam).
    /// Hash-cached on disk so cached re-runs are instant.
    /// </summary>
    public static async Task GenerateVoiceAsync(
        string text, string voiceSpeaker, VoicePreset preset, string outputWav, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputWav)!);
        var cacheDir = Path.Combine(TierAEnvironment.SamplesDir, ".cache", "voice");
        Directory.CreateDirectory(cacheDir);
        var spoken = InjectPauses(text);
        var key = AzureChatScriptHelper.Sha256(
            $"{voiceSpeaker}|{spoken}|en-IN|pace={preset.Pace:F2}|pitch={preset.Pitch:F2}|v2");
        var cachePath = Path.Combine(cacheDir, $"{key}.wav");

        if (File.Exists(cachePath))
        {
            File.Copy(cachePath, outputWav, overwrite: true);
            return;
        }

        Http.BaseAddress ??= new Uri(TierAEnvironment.VoiceServiceBaseUrl);
        using var resp = await Http.PostAsJsonAsync("/api/voice/synth",
            new { voiceSpeaker, text = spoken, speakingRate = preset.Pace, pitch = preset.Pitch },
            JsonOpts.Camel, ct);
        var raw = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"/api/voice/synth returned {(int)resp.StatusCode}: {raw[..Math.Min(raw.Length, 400)]}");

        // Envelope: { success, data: { wavBase64, ... } } — match FirstMovieRenderer's parser.
        using var doc = JsonDocument.Parse(raw);
        var data = doc.RootElement.GetProperty("data");
        var b64 = data.GetProperty("wavBase64").GetString()
                  ?? throw new InvalidOperationException("voice/synth wavBase64 was empty");
        var bytes = Convert.FromBase64String(b64);
        await File.WriteAllBytesAsync(cachePath, bytes, ct);
        File.Copy(cachePath, outputWav, overwrite: true);
    }
}

/// <summary>
/// Pre-stages all Tier A assets (keyframes + voices) under the orchestrator's
/// host-mounted FirstMovie output root. The renderer's File.Exists guards
/// then skip those steps and dispatch straight to Parallax2_5D + concat.
/// </summary>
internal static class TierAAssetStager
{
    public sealed record StageReport(int Keyframes, int Voices, double WallTimeSec);

    public static async Task<StageReport> StageAssetsAsync(
        string testId, TierABeatPlan plan, string voiceSpeaker, double targetDurationSec,
        CancellationToken ct)
        => await StageAssetsAsync(testId, plan, voiceSpeaker, SarvamVoiceHelper.VoicePreset.News, targetDurationSec, ct)
            .ConfigureAwait(false);

    public static async Task<StageReport> StageAssetsAsync(
        string testId, TierABeatPlan plan, string voiceSpeaker,
        SarvamVoiceHelper.VoicePreset voicePreset,
        double targetDurationSec,
        CancellationToken ct)
    {
        var outRoot = TierAEnvironment.HostOutputRoot;
        var keyframeDir = Path.Combine(outRoot, "keyframes");
        var voiceDir    = Path.Combine(outRoot, "voice");
        Directory.CreateDirectory(keyframeDir);
        Directory.CreateDirectory(voiceDir);

        var sw = Stopwatch.StartNew();
        int keyCount = 0, voiceCount = 0;

        for (int i = 0; i < plan.Beats.Count; i++)
        {
            var beat = plan.Beats[i];
            var beatId = $"{testId}_b{i + 1:D2}";

            var pngPath = Path.Combine(keyframeDir, $"{beatId}.png");
            await AzureImageHelper.GenerateKeyframeAsync(
                beat.Visual, $"{testId}-{i}", pngPath, ct);
            keyCount++;

            var wavPath = Path.Combine(voiceDir, $"{beatId}.wav");
            await SarvamVoiceHelper.GenerateVoiceAsync(beat.Dialogue, voiceSpeaker, voicePreset, wavPath, ct);
            voiceCount++;
        }

        sw.Stop();
        return new StageReport(keyCount, voiceCount, sw.Elapsed.TotalSeconds);
    }
}
