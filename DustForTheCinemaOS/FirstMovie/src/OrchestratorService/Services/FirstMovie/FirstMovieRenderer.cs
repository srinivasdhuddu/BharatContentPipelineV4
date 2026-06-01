// Cinema OS Phase X Â· M.1b.1 (KAN-17) â€” FirstMovie integration finale.
// KAN-26 (Story 1) refactor: per-shot mp4 emission + concat replaces the
// previous single bulk RenderIR submission. The pipeline is now:
//
//   1. For every shot with a VoiceSpeaker â†’ POST /api/voice/synth (KAN-21)
//      â†’ save WAV under {OutputRoot}/voice/{beatId}.wav.
//   2. For every shot â†’ POST /api/assetfactory/keyframe (KAN-23) â†’ save PNG
//      under {OutputRoot}/keyframes/{beatId}.png.
//   3. For every shot â†’ POST /api/animator/animate (KAN-20) â†’ save MP4 under
//      {OutputRoot}/shots/{beatId}.mp4. Today's animator is the Wav2Lip
//      talking-head path; per-engine dispatch lands in stories KAN-28/27/30.
//      Per-shot SHA-256 + render-elapsed are recorded.
//   4. Concat the per-shot mp4s in ShotIndex order via FirstMovieShotConcat
//      (ffmpeg concat demuxer for hard-cut chains, xfade filter graph when
//      any CutToNext is Dissolve/Fade) â†’ final {OutputRoot}/firstmovie.mp4.
//   5. SHA-256 the final film + atomically rewrite manifest.json with
//      VideoPath + VideoSha256 + RenderedAtUtc + RenderElapsedSec +
//      ShotAssets[] (now carrying engine + shotMp4Sha256 + shotRenderElapsedSec).
//
// Determinism contract: same script + same per-shot mp4s + same transition
// spec â†’ byte-identical final-mp4 SHA-256.
//
// Honest dependencies: every persisted asset corresponds to a real HTTP
// response. No silent fallback â€” voice/keyframe/animator failures stop the
// run and surface stage + detail to the caller.

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;

namespace OrchestratorService.Services.FirstMovie;

public interface IFirstMovieRenderer
{
    Task<FirstMovieRenderResult> RenderAsync(FirstMovieRenderRequest request, CancellationToken ct);
}

public sealed record FirstMovieRenderRequest(
    string? ManifestPath = null,
    string? OutputFileName = null,
    bool ForceRebuild = false,
    // KAN-29 (Story 5) — Cinema OS UX render-mode dropdown wiring.
    // Job-wide engine pin: when set, every shot in the manifest plan is
    // re-engined to this value before the per-shot dispatcher fires. Use
    // null to mean "Auto" (director's per-beat choice survives).
    ShotEngine? EngineOverride = null,
    // Per-beat engine pins: takes precedence over EngineOverride for any
    // beatId in the dictionary. Beats not in the dictionary inherit either
    // EngineOverride (if set) or the director's choice.
    IReadOnlyDictionary<string, ShotEngine>? EngineOverrides = null,
    // KAN-25 (Story 6) — Phase Y honest-fallback render-tier selection.
    // Null defaults to Standard (Phase X laptop). PremiumCloud routes
    // through PhaseYTierGuard, which honestly queues when hardware is
    // offline rather than silently downgrading.
    RenderTier? RenderTier = null);

public sealed record FirstMovieRenderResult(
    bool Success,
    FirstMovieManifest Manifest,
    string ManifestPath,
    string? VideoPath,
    string? VideoSha256,
    double RenderElapsedSec,
    string? FailureStage,
    string? FailureDetail);

public sealed class FirstMovieRenderer : IFirstMovieRenderer
{
    private readonly HttpClient _http;
    private readonly FirstMovieOptions _opts;
    private readonly IFirstMovieShotConcat _concat;
    private readonly IFirstMovieParallaxDispatcher _parallax;
    private readonly IFirstMovieCinematic3DDispatcher _cinematic3D;
    private readonly IFirstMovieTalkingCharacter3DDispatcher _talkingChar3D;
    private readonly ILogger<FirstMovieRenderer> _log;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public FirstMovieRenderer(
        HttpClient http,
        IOptions<FirstMovieOptions> opts,
        IFirstMovieShotConcat concat,
        IFirstMovieParallaxDispatcher parallax,
        IFirstMovieCinematic3DDispatcher cinematic3D,
        IFirstMovieTalkingCharacter3DDispatcher talkingChar3D,
        ILogger<FirstMovieRenderer> log)
    {
        _http = http;
        _opts = opts.Value;
        _concat = concat;
        _parallax = parallax;
        _cinematic3D = cinematic3D;
        _talkingChar3D = talkingChar3D;
        _log = log;
        if (_http.BaseAddress is null)
            _http.BaseAddress = new Uri(_opts.GatewayBaseUrl);
        // Talking-head pipelines stream slowly; 5 min per call is a reasonable
        // ceiling for the per-shot animator submissions.
        if (_http.Timeout < TimeSpan.FromMinutes(5))
            _http.Timeout = TimeSpan.FromMinutes(5);
    }

    public async Task<FirstMovieRenderResult> RenderAsync(FirstMovieRenderRequest request, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        Directory.CreateDirectory(_opts.OutputRoot);
        var manifestPath = request.ManifestPath ?? Path.Combine(_opts.OutputRoot, "manifest.json");

        if (!File.Exists(manifestPath))
        {
            return Fail(default!, manifestPath, sw, "load-manifest",
                $"Manifest not found at {manifestPath}. Run /api/firstmovie/produce first.");
        }

        FirstMovieManifest manifest;
        try
        {
            var json = await File.ReadAllTextAsync(manifestPath, ct).ConfigureAwait(false);
            manifest = JsonSerializer.Deserialize<FirstMovieManifest>(json, JsonOpts)
                       ?? throw new InvalidOperationException("manifest.json deserialised to null.");
        }
        catch (Exception ex)
        {
            return Fail(default!, manifestPath, sw, "load-manifest", ex.Message);
        }

        // KAN-29 (Story 5) — apply Cinema OS render-mode overrides to the loaded
        // plan before the per-shot dispatcher matrix runs. Per-beat overrides
        // win over the job-wide pin; both are optional ("Auto" = no override).
        manifest = ApplyEngineOverrides(manifest, request);

        var voiceDir    = EnsureSubdir("voice");
        var keyframeDir = EnsureSubdir("keyframes");
        var shotsDir    = EnsureSubdir("shots");
        var concatDir   = EnsureSubdir("concat");
        var parallaxDir = EnsureSubdir("parallax");
        var cinematicDir = EnsureSubdir("cinematic3d");
        var tc3dDir     = EnsureSubdir("talkingchar3d");

        var bundle = manifest.Bundle ?? CanonicalScript.Bundle;
        var beatsById = bundle.Beats.ToDictionary(b => b.Id, StringComparer.Ordinal);
        var keyframeMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var voiceMap    = new Dictionary<string, string>(StringComparer.Ordinal);
        var shotMp4Map  = new Dictionary<string, string>(StringComparer.Ordinal);
        var shotElapsed = new Dictionary<string, double>(StringComparer.Ordinal);
        var driftMap    = new Dictionary<string, double>(StringComparer.Ordinal);
        var qcMap       = new Dictionary<string, string>(StringComparer.Ordinal);

        // Step 1 â€” voice synthesis.
        foreach (var shot in manifest.Plan.Shots.OrderBy(s => s.Index))
        {
            if (string.IsNullOrWhiteSpace(shot.VoiceSpeaker)) continue;
            if (!beatsById.TryGetValue(shot.BeatId, out var beat) || string.IsNullOrWhiteSpace(beat.DialogueText))
            {
                _log.LogWarning("Shot {Idx} ({BeatId}) has VoiceSpeaker='{Speaker}' but the beat carries no dialogueText; skipping voice.",
                    shot.Index, shot.BeatId, shot.VoiceSpeaker);
                continue;
            }

            var voicePath = Path.Combine(voiceDir, $"{shot.BeatId}.wav");
            if (request.ForceRebuild || !File.Exists(voicePath))
            {
                try
                {
                    var resp = await _http.PostAsJsonAsync("/api/voice/synth", new
                    {
                        voiceSpeaker = shot.VoiceSpeaker,
                        text         = beat.DialogueText
                    }, ct).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                    {
                        var detail = await SafeReadAsync(resp, ct).ConfigureAwait(false);
                        return Fail(manifest, manifestPath, sw, "voice-synth",
                            $"POST /api/voice/synth for beat {shot.BeatId} returned {(int)resp.StatusCode}: {detail}");
                    }
                    var env = await resp.Content.ReadFromJsonAsync<VoiceSynthEnvelope>(JsonOpts, ct).ConfigureAwait(false);
                    if (env?.Data is null || string.IsNullOrEmpty(env.Data.WavBase64))
                        return Fail(manifest, manifestPath, sw, "voice-synth",
                            $"/api/voice/synth returned an empty payload for beat {shot.BeatId}.");
                    await File.WriteAllBytesAsync(voicePath, Convert.FromBase64String(env.Data.WavBase64), ct).ConfigureAwait(false);
                }
                catch (HttpRequestException hex)
                {
                    return Fail(manifest, manifestPath, sw, "voice-synth",
                        $"Voice service unreachable for beat {shot.BeatId}: {hex.Message}");
                }
            }
            voiceMap[shot.BeatId] = voicePath;
        }

        // Step 2 â€” keyframe generation (KAN-23 contract).
        foreach (var shot in manifest.Plan.Shots.OrderBy(s => s.Index))
        {
            if (!beatsById.TryGetValue(shot.BeatId, out var beat))
                return Fail(manifest, manifestPath, sw, "keyframe",
                    $"Plan references unknown beat id '{shot.BeatId}'.");

            var keyframePath = Path.Combine(keyframeDir, $"{shot.BeatId}.png");
            if (request.ForceRebuild || !File.Exists(keyframePath))
            {
                try
                {
                    // KAN-34: scenic shots may carry no Characters[] (establishing
                    // wide / environment beats). The keyframe controller still
                    // requires a known FirstMovie identity for InstantID. Fall
                    // back to "narrator" — generic reference face that does not
                    // appear in the final 3D dispatch (keyframes are reference
                    // stills only; Cinematic3D renders from env + rig).
                    var characterId = shot.Characters.FirstOrDefault();
                    if (string.IsNullOrWhiteSpace(characterId)) characterId = "narrator";
                    var prompt = beat.VisualDescription ?? beat.DialogueText
                                 ?? beat.ActionDescription ?? $"{beat.Emotion} {beat.Kind} shot at {beat.EnvironmentId}";
                    var resp = await _http.PostAsJsonAsync("/api/assetfactory/keyframe", new
                    {
                        characterId,
                        environmentId    = beat.EnvironmentId,
                        promptDescription= prompt,
                        emotion          = beat.Emotion,
                        seed             = HashSeed(shot.BeatId),
                        width            = 1920,
                        height           = 1080
                    }, ct).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                    {
                        var detail = await SafeReadAsync(resp, ct).ConfigureAwait(false);
                        return Fail(manifest, manifestPath, sw, "keyframe",
                            $"POST /api/assetfactory/keyframe for beat {shot.BeatId} returned {(int)resp.StatusCode}: {detail}");
                    }
                    var env = await resp.Content.ReadFromJsonAsync<KeyframeEnvelope>(JsonOpts, ct).ConfigureAwait(false);
                    if (env?.Data is null || string.IsNullOrEmpty(env.Data.PngBase64))
                        return Fail(manifest, manifestPath, sw, "keyframe",
                            $"/api/assetfactory/keyframe returned an empty payload for beat {shot.BeatId}.");
                    await File.WriteAllBytesAsync(keyframePath, Convert.FromBase64String(env.Data.PngBase64), ct).ConfigureAwait(false);
                }
                catch (HttpRequestException hex)
                {
                    return Fail(manifest, manifestPath, sw, "keyframe",
                        $"Asset factory unreachable for beat {shot.BeatId}: {hex.Message}");
                }
            }
            keyframeMap[shot.BeatId] = keyframePath;
        }

        // Step 3 - per-shot render dispatch by engine (KAN-28).
        //   * TalkingCharacter2D -> Wav2Lip animator (KAN-20).
        //   * Parallax2_5D / Slideshow -> IFirstMovieParallaxDispatcher.
        //   * Cinematic3D -> IFirstMovieCinematic3DDispatcher (KAN-27).
        //   * TalkingCharacter3D -> IFirstMovieTalkingCharacter3DDispatcher (KAN-30).
        // No silent fallback - an unsupported engine surfaces as a
        // stage="animator" failure with the corresponding KAN pointer.
        foreach (var shot in manifest.Plan.Shots.OrderBy(s => s.Index))
        {
            var shotPath = Path.Combine(shotsDir, $"{shot.BeatId}.mp4");
            voiceMap.TryGetValue(shot.BeatId, out var voicePath);
            keyframeMap.TryGetValue(shot.BeatId, out var keyframePath);
            var shotSw = Stopwatch.StartNew();

            if (request.ForceRebuild || !File.Exists(shotPath))
            {
                if (shot.Engine == ShotEngine.Parallax2_5D || shot.Engine == ShotEngine.Slideshow)
                {
                    if (string.IsNullOrEmpty(keyframePath))
                        return Fail(manifest, manifestPath, sw, "animator",
                            $"Shot {shot.Index} ({shot.BeatId}) engine={shot.Engine} requires a keyframe but none was produced.");
                    try
                    {
                        await _parallax.DispatchAsync(new ParallaxShotRequest(
                            BeatId:          shot.BeatId,
                            KeyframePath:    keyframePath,
                            VoicePath:       voicePath,
                            DurationSec:     shot.DurationSec,
                            Camera:          shot.Camera,
                            OutputPath:      shotPath,
                            IntermediateDir: parallaxDir,
                            Engine:          shot.Engine,
                            UseSinglePlane:  manifest.RenderOptions?.UseSinglePlane == true), ct).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        return Fail(manifest, manifestPath, sw, "parallax",
                            $"Parallax dispatcher failed for beat {shot.BeatId} (engine={shot.Engine}): {ex.Message}");
                    }
                }
                else if (shot.Engine == ShotEngine.TalkingCharacter2D)
                {
                    if (string.IsNullOrEmpty(voicePath))
                        return Fail(manifest, manifestPath, sw, "animator",
                            $"Shot {shot.Index} ({shot.BeatId}) engine=TalkingCharacter2D has no VoiceSpeaker - the Wav2Lip path requires voice.");
                    if (string.IsNullOrEmpty(keyframePath))
                        return Fail(manifest, manifestPath, sw, "animator",
                            $"Shot {shot.Index} ({shot.BeatId}) engine=TalkingCharacter2D has no keyframe.");
                    var animErr = await CallAnimatorAsync(shot, keyframePath, voicePath, shotPath, ct).ConfigureAwait(false);
                    if (animErr is not null)
                        return Fail(manifest, manifestPath, sw, "animator", animErr);
                }
                else if (shot.Engine == ShotEngine.TalkingCharacter3D)
                {
                    if (string.IsNullOrEmpty(voicePath))
                        return Fail(manifest, manifestPath, sw, "talkingchar3d",
                            $"Shot {shot.Index} ({shot.BeatId}) engine=TalkingCharacter3D requires voice synthesis - the rigged-viseme path is dialogue-only.");
                    if (shot.Characters is null || shot.Characters.Count == 0)
                        return Fail(manifest, manifestPath, sw, "talkingchar3d",
                            $"Shot {shot.Index} ({shot.BeatId}) engine=TalkingCharacter3D requires a Characters[0] for the speaker.");
                    try
                    {
                        var tcRes = await _talkingChar3D.DispatchAsync(new TalkingCharacter3DShotRequest(
                            BeatId:          shot.BeatId,
                            CharacterId:     shot.Characters[0],
                            VoicePath:       voicePath,
                            DurationSec:     shot.DurationSec,
                            Camera:          shot.Camera,
                            Lens:            shot.Lens,
                            Lighting:        shot.Lighting ?? string.Empty,
                            OutputPath:      shotPath,
                            IntermediateDir: tc3dDir,
                            Engine:          shot.Engine), ct).ConfigureAwait(false);
                        if (tcRes.DriftMs is double d) driftMap[shot.BeatId] = d;
                        qcMap[shot.BeatId] = tcRes.Qc;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        return Fail(manifest, manifestPath, sw, "talkingchar3d",
                            $"TalkingCharacter3D dispatcher failed for beat {shot.BeatId}: {ex.Message}");
                    }
                }
                else if (shot.Engine == ShotEngine.Cinematic3D)
                {
                    try
                    {
                        // KAN-27/KAN-34: scenic Establishing shots may carry no
                        // characters in the plan (b01/b02 in firstmovie). The
                        // Cinematic3D dispatcher requires at least one rigged
                        // body in the scene to compose camera+lighting against.
                        // Fall back to "narrator" — the generic rigged blend —
                        // so the env still renders cinematically without an
                        // empty stage. The body is dressed as a sage/observer
                        // by RiggingService and will not block the wide shot.
                        var c3dCharacters = shot.Characters is { Count: > 0 }
                            ? shot.Characters
                            : new List<string> { "narrator" };
                        await _cinematic3D.DispatchAsync(new Cinematic3DShotRequest(
                            BeatId:          shot.BeatId,
                            EnvironmentId:   shot.EnvironmentId,
                            Characters:      c3dCharacters,
                            VoicePath:       voicePath,
                            DurationSec:     shot.DurationSec,
                            Camera:          shot.Camera,
                            Lens:            shot.Lens,
                            Lighting:        shot.Lighting ?? string.Empty,
                            OutputPath:      shotPath,
                            IntermediateDir: cinematicDir,
                            Engine:          shot.Engine), ct).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        return Fail(manifest, manifestPath, sw, "cinematic3d",
                            $"Cinematic3D dispatcher failed for beat {shot.BeatId}: {ex.Message}");
                    }
                }
                else
                {
                    return Fail(manifest, manifestPath, sw, "animator",
                        $"Shot {shot.Index} ({shot.BeatId}) engine={shot.Engine} has no dispatcher.");
                }
            }
            shotSw.Stop();

            if (!File.Exists(shotPath))
                return Fail(manifest, manifestPath, sw, "animator",
                    $"Dispatcher returned success for beat {shot.BeatId} but {shotPath} is missing on disk.");

            shotMp4Map[shot.BeatId]   = shotPath;
            shotElapsed[shot.BeatId]  = Math.Round(shotSw.Elapsed.TotalSeconds, 3);
        }

        // Step 4 â€” concat per-shot mp4s into the final film.
        var outputName = string.IsNullOrWhiteSpace(request.OutputFileName) ? "firstmovie.mp4" : request.OutputFileName!;
        var finalPath  = Path.Combine(_opts.OutputRoot, outputName);
        var concatEntries = manifest.Plan.Shots
            .OrderBy(s => s.Index)
            .Select(s => new ShotConcatEntry(
                Mp4Path:     shotMp4Map[s.BeatId],
                DurationSec: s.DurationSec,
                CutToNext:   s.CutToNext,
                ShotIndex:   s.Index))
            .ToList();
        try
        {
            await _concat.ConcatAsync(new ShotConcatRequest(concatEntries, finalPath, concatDir), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Fail(manifest, manifestPath, sw, "concat", ex.Message);
        }

        if (!File.Exists(finalPath))
            return Fail(manifest, manifestPath, sw, "concat",
                $"Concat helper reported success but {finalPath} is missing on disk.");

        // Step 5 â€” Hash + rewrite manifest atomically.
        var sha = await ComputeSha256Async(finalPath, ct).ConfigureAwait(false);
        sw.Stop();

        var shotAssets = new List<FirstMovieShotAsset>(manifest.Plan.Shots.Count);
        foreach (var shot in manifest.Plan.Shots.OrderBy(s => s.Index))
        {
            keyframeMap.TryGetValue(shot.BeatId, out var kf);
            voiceMap.TryGetValue(shot.BeatId, out var vp);
            shotMp4Map.TryGetValue(shot.BeatId, out var mp4);
            shotElapsed.TryGetValue(shot.BeatId, out var elapsed);
            driftMap.TryGetValue(shot.BeatId, out var drift);
            qcMap.TryGetValue(shot.BeatId, out var qc);
            string? mp4Sha = mp4 is not null ? await ComputeSha256Async(mp4, ct).ConfigureAwait(false) : null;
            shotAssets.Add(new FirstMovieShotAsset(
                BeatId:               shot.BeatId,
                ShotIndex:            shot.Index,
                KeyframePath:         kf ?? string.Empty,
                VoicePath:            vp,
                ShotVideoPath:        mp4,
                VoiceSpeaker:         shot.VoiceSpeaker,
                Engine:               shot.Engine,
                ShotMp4Sha256:        mp4Sha,
                ShotRenderElapsedSec: elapsed > 0 ? elapsed : null,
                LipSyncDriftMs:       driftMap.ContainsKey(shot.BeatId) ? drift : (double?)null,
                Qc:                   qc));
        }

        var updated = manifest with
        {
            VideoPath        = finalPath,
            VideoSha256      = sha,
            RenderedAtUtc    = DateTime.UtcNow.ToString("O"),
            RenderElapsedSec = Math.Round(sw.Elapsed.TotalSeconds, 3),
            ShotAssets       = shotAssets
        };
        await WriteAtomicAsync(manifestPath, JsonSerializer.Serialize(updated, JsonOpts), ct).ConfigureAwait(false);

        _log.LogInformation("M.1 render complete: {Video} sha256={Sha} shots={Count} elapsed={Elapsed:F1}s",
            finalPath, sha, shotAssets.Count, sw.Elapsed.TotalSeconds);

        return new FirstMovieRenderResult(
            Success: true,
            Manifest: updated,
            ManifestPath: manifestPath,
            VideoPath: finalPath,
            VideoSha256: sha,
            RenderElapsedSec: sw.Elapsed.TotalSeconds,
            FailureStage: null,
            FailureDetail: null);
    }

    // â”€â”€ helpers â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private string EnsureSubdir(string name)
    {
        var p = Path.Combine(_opts.OutputRoot, name);
        Directory.CreateDirectory(p);
        return p;
    }

    /// <summary>
    /// KAN-29 (Story 5) — Apply Cinema OS render-mode overrides to a loaded
    /// manifest. Per-beat overrides win over the job-wide pin; both are
    /// optional. Returns the same manifest when no override is set.
    /// Public-static for direct unit testing without the renderer DI graph.
    /// </summary>
    public static FirstMovieManifest ApplyEngineOverrides(FirstMovieManifest manifest, FirstMovieRenderRequest request)
    {
        if (request.EngineOverride is null && (request.EngineOverrides is null || request.EngineOverrides.Count == 0))
            return manifest;
        var perBeat = request.EngineOverrides;
        var jobWide = request.EngineOverride;
        var newShots = manifest.Plan.Shots.Select(s =>
        {
            ShotEngine? pin = null;
            if (perBeat is not null && perBeat.TryGetValue(s.BeatId, out var beatPin))
                pin = beatPin;
            else if (jobWide is ShotEngine jw)
                pin = jw;
            return pin is null ? s : s with { Engine = pin.Value };
        }).ToList();
        var newPlan = manifest.Plan with { Shots = newShots };
        return manifest with { Plan = newPlan };
    }

    /// <summary>
    /// KAN-20 Wav2Lip animator call. Returns null on success, or an error
    /// detail string on failure (caller wraps it in a Fail() result).
    /// </summary>
    private async Task<string?> CallAnimatorAsync(ShotEntry shot, string keyframePath, string voicePath, string shotPath, CancellationToken ct)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync("/api/animator/animate", new
            {
                keyframePath = keyframePath,
                voicePath    = voicePath,
                outputPath   = shotPath,
                fps          = 30,
                durationSec  = shot.DurationSec
            }, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                var detail = await SafeReadAsync(resp, ct).ConfigureAwait(false);
                return $"POST /api/animator/animate for beat {shot.BeatId} returned {(int)resp.StatusCode}: {detail}";
            }
            var env = await resp.Content.ReadFromJsonAsync<AnimatorEnvelope>(JsonOpts, ct).ConfigureAwait(false);
            if (env?.Data is null)
                return $"/api/animator/animate returned no payload for beat {shot.BeatId}.";
            if (!string.IsNullOrEmpty(env.Data.Mp4Base64))
                await File.WriteAllBytesAsync(shotPath, Convert.FromBase64String(env.Data.Mp4Base64), ct).ConfigureAwait(false);
            return null;
        }
        catch (HttpRequestException hex)
        {
            return $"Animator service unreachable for beat {shot.BeatId}: {hex.Message}";
        }
    }

    private static int HashSeed(string beatId)
    {
        // 32-bit deterministic seed per beat â€” keeps keyframes reproducible.
        unchecked
        {
            int h = 17;
            foreach (var c in beatId) h = h * 31 + c;
            return h & int.MaxValue;
        }
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken ct)
    {
        await using var fs = File.OpenRead(path);
        using var sha = SHA256.Create();
        var bytes = await sha.ComputeHashAsync(fs, ct).ConfigureAwait(false);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static async Task<string> SafeReadAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        try { return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false); }
        catch { return "(no body)"; }
    }

    private static async Task WriteAtomicAsync(string path, string contents, CancellationToken ct)
    {
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, contents, ct).ConfigureAwait(false);
        File.Move(tmp, path, overwrite: true);
    }

    private FirstMovieRenderResult Fail(FirstMovieManifest? m, string manifestPath, Stopwatch sw, string stage, string detail)
    {
        sw.Stop();
        _log.LogError("M.1 render failed at {Stage}: {Detail}", stage, detail);
        return new FirstMovieRenderResult(
            Success: false,
            Manifest: m!,
            ManifestPath: manifestPath,
            VideoPath: null,
            VideoSha256: null,
            RenderElapsedSec: sw.Elapsed.TotalSeconds,
            FailureStage: stage,
            FailureDetail: detail);
    }

    // â”€â”€ envelopes â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private sealed record VoiceSynthEnvelope(bool Success, VoiceSynthData? Data, string? Error);
    private sealed record VoiceSynthData(
        string VoiceSpeaker,
        string ProviderId,
        string VoiceId,
        string Language,
        double DurationSeconds,
        string WavBase64);

    private sealed record KeyframeEnvelope(bool Success, KeyframeData? Data, string? Error);
    private sealed record KeyframeData(string PngBase64, string? Sha256);

    private sealed record AnimatorEnvelope(bool Success, AnimatorData? Data, string? Error);
    private sealed record AnimatorData(string VideoPath, string? Mp4Base64, string? Sha256, double DurationSec);
}
