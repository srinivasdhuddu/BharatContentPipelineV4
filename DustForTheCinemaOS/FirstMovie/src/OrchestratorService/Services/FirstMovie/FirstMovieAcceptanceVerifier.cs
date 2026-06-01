// Cinema OS Phase X · M.1 (KAN-9) — First Real Movie Acceptance Verifier.
//
// Maps the 12-point KAN-9 Definition of Done onto programmatic checks where
// possible, plus one human-gated check (#9 user watches and confirms).
//
//   #1 voices       -> count of distinct VoiceSpeaker in plan.shots == 3
//                      and matches {narrator, arjuna, krishna}.
//   #2 face match   -> caller-supplied krishnaFaceSimilarity >= 0.95.
//   #3 lip-sync     -> KAN-19: real measurement via
//                      POST /api/lipsync/drift-check (videoPath, voicePath).
//                      Falls back to caller-supplied maxLipSyncDriftMs, then
//                      passed=null on extraction failure (never faked).
//   #4a voice LUFS  -> ffmpeg ebur128 on optional voice WAV; -16..-12 LUFS.
//   #4b BGM duck    -> -10 dB target, verified by the producer mux step;
//                      surfaced here as a manual check unless a separate
//                      voice-only + bgm-only loudness pair is provided.
//   #5 dur equality -> ffprobe(video) == sum(plan.shot durations) within 1s.
//   #6 reproducible -> SHA-256(video) == SHA-256(rerunVideo) when rerun
//                      path is supplied; otherwise pending.
//   #7 zero paid    -> caller-supplied paidApiCallCount == 0.
//   #8 render time  -> caller-supplied renderElapsedMin <= 60.
//   #9 user accept  -> manual gate, always pending until flipped via
//                      /api/firstmovie/manual-accept.
//
// The verifier never invents data. Anything it cannot measure stays
// "pending" with Passed=null so the report cannot lie about completeness.

using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;
using SharedLibrary.LipSync;

namespace OrchestratorService.Services.FirstMovie;

public interface IFirstMovieAcceptanceVerifier
{
    Task<AcceptanceReport> VerifyAsync(VerifyRequest req, FirstMovieManifest manifest, CancellationToken ct);

    /// <summary>
    /// KAN-19 — Real-ms lip-sync drift measurement on a rendered mp4. Routes through
    /// the gateway to <c>POST /api/lipsync/drift-check</c>. Returns <c>null</c> if the
    /// downstream extractor cannot produce a value; never invents a number.
    /// </summary>
    Task<double?> MeasureLipSyncDriftAsync(string videoPath, string voicePath, CancellationToken ct);
}

public sealed class FirstMovieAcceptanceVerifier : IFirstMovieAcceptanceVerifier
{
    private readonly FirstMovieOptions _opts;
    private readonly HttpClient _http;
    private readonly ILogger<FirstMovieAcceptanceVerifier> _log;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public FirstMovieAcceptanceVerifier(
        HttpClient http,
        IOptions<FirstMovieOptions> opts,
        ILogger<FirstMovieAcceptanceVerifier> log)
    {
        _opts = opts.Value;
        _log = log;
        _http = http;
        if (_http.BaseAddress is null)
            _http.BaseAddress = new Uri(_opts.GatewayBaseUrl);
    }

    public async Task<double?> MeasureLipSyncDriftAsync(string videoPath, string voicePath, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(videoPath) || string.IsNullOrWhiteSpace(voicePath))
            return null;
        try
        {
            var body = new DriftCheckRequest(videoPath, voicePath, ThreshMs: 100.0);
            var res  = await _http.PostAsJsonAsync("/api/lipsync/drift-check", body, ct);
            if (!res.IsSuccessStatusCode)
            {
                _log.LogWarning("drift-check returned {Status} for {Video}", (int)res.StatusCode, videoPath);
                return null;
            }
            var parsed = await res.Content.ReadFromJsonAsync<DriftCheckResponse>(cancellationToken: ct);
            return parsed?.DriftMs;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "drift-check failed for {Video} / {Voice}", videoPath, voicePath);
            return null;
        }
    }

    public async Task<AcceptanceReport> VerifyAsync(VerifyRequest req, FirstMovieManifest manifest, CancellationToken ct)
    {
        var checks = new List<AcceptanceCheck>();

        // #1 distinct character voices.
        var speakers = manifest.Plan.Shots
            .Where(s => !string.IsNullOrEmpty(s.VoiceSpeaker))
            .Select(s => s.VoiceSpeaker!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s)
            .ToArray();
        var expectedSpeakers = new[] { "arjuna", "krishna", "narrator" };
        var voicesOk = speakers.SequenceEqual(expectedSpeakers, StringComparer.OrdinalIgnoreCase);
        checks.Add(new("#1", "Three distinct character voices", "automatic", voicesOk,
            "speakers={arjuna,krishna,narrator}",
            "speakers={" + string.Join(",", speakers) + "}",
            voicesOk ? null : "Plan does not assign all three required speakers."));

        // #2 face similarity.
        checks.Add(BoolFromMetric("#2", "Same Krishna face >=95% similarity",
            req.KrishnaFaceSimilarity, threshold: 0.95, comparison: ">=",
            expected: ">= 0.95",
            note: req.KrishnaFaceSimilarity is null
                ? "Run face similarity scorer (InsightFace) and POST again."
                : null));

        // #3 lip-sync drift — KAN-19. Caller-supplied value wins (operators can
        // override with offline measurements); otherwise we measure live via the
        // gateway when both video and voice tracks are on disk. Final fallback is
        // passed=null so the report cannot lie about completeness.
        double? driftMs = req.MaxLipSyncDriftMs;
        string  driftSource = req.MaxLipSyncDriftMs is null ? "unmeasured" : "caller-supplied";
        if (driftMs is null
            && !string.IsNullOrWhiteSpace(req.VoiceTrackPath)
            && File.Exists(req.VideoPath)
            && File.Exists(req.VoiceTrackPath!))
        {
            driftMs = await MeasureLipSyncDriftAsync(req.VideoPath, req.VoiceTrackPath!, ct);
            if (driftMs is not null) driftSource = "drift-check";
        }
        checks.Add(BoolFromMetric("#3", "Lip-sync drift <=60 ms",
            driftMs, threshold: 60.0, comparison: "<=",
            expected: "<= 60 ms",
            note: driftMs is null
                ? "Could not measure: ensure videoPath + voiceTrackPath exist and CinematicRenderService /api/lipsync/drift-check is reachable."
                : $"source={driftSource}"));

        // #4 voice LUFS — KAN-22: prefer the voice-only WAV when available; otherwise
        // fall back to ebur128 over the muxed video's audio track. With the loudnorm
        // chain in FfmpegCommandBuilder the muxed track also lands near -14 LUFS.
        AcceptanceCheck lufsCheck;
        string? lufsSource = null;
        double? lufs = null;
        if (!string.IsNullOrWhiteSpace(req.VoiceTrackPath) && File.Exists(req.VoiceTrackPath))
        {
            lufs = await MeasureIntegratedLufsAsync(req.VoiceTrackPath!, ct);
            lufsSource = "voiceTrackPath";
        }
        else if (File.Exists(req.VideoPath))
        {
            lufs = await MeasureIntegratedLufsAsync(req.VideoPath, ct);
            lufsSource = "videoPath audio track";
        }

        if (lufs is double v)
        {
            var ok = v >= -16.0 && v <= -12.0;
            lufsCheck = new("#4a", "Voice integrated loudness ~ -14 LUFS", "automatic", ok,
                "-16..-12 LUFS",
                v.ToString("F2", CultureInfo.InvariantCulture) + $" LUFS (source: {lufsSource})",
                ok ? null : "loudnorm chain in FfmpegCommandBuilder may need re-tuning.");
        }
        else
        {
            lufsCheck = new("#4a", "Voice integrated loudness ~ -14 LUFS", "automatic", null,
                "-16..-12 LUFS", "ebur128 returned no measurement",
                "Install ffmpeg with ebur128 filter, or pass voiceTrackPath in /verify.");
        }
        checks.Add(lufsCheck);

        // #4b BGM duck — KAN-22: now automatic.
        //   • If the final mix contained no BGM (HasBgm==false), ducking is N/A → auto-pass.
        //   • If both voiceTrackPath and bgmTrackPath are provided, measure both
        //     and confirm BGM integrated loudness sits ≥ 9 dB below voice loudness.
        //   • Otherwise we cannot prove it without sidechain telemetry → null + directive.
        AcceptanceCheck duckCheck;
        if (req.HasBgm == false)
        {
            duckCheck = new("#4b", "BGM ducked under voice -10 dB", "automatic", true,
                "BGM bus -10 dB under voice bus during dialogue",
                "n/a — final mix has no BGM track",
                "FfmpegCommandBuilder skipped sidechaincompress because Audio.MusicInputId was null.");
        }
        else if (!string.IsNullOrWhiteSpace(req.VoiceTrackPath) && File.Exists(req.VoiceTrackPath)
              && !string.IsNullOrWhiteSpace(req.BgmTrackPath)   && File.Exists(req.BgmTrackPath))
        {
            var voiceLufs = await MeasureIntegratedLufsAsync(req.VoiceTrackPath!, ct);
            var bgmLufs   = await MeasureIntegratedLufsAsync(req.BgmTrackPath!,   ct);
            if (voiceLufs is double vL && bgmLufs is double bL)
            {
                var gap = vL - bL;
                var ok  = gap >= 9.0;
                duckCheck = new("#4b", "BGM ducked under voice -10 dB", "automatic", ok,
                    "voice − BGM ≥ 9 dB",
                    $"voice={vL:F2} LUFS, bgm={bL:F2} LUFS, gap={gap:F2} dB",
                    ok ? null : "sidechaincompress in FfmpegCommandBuilder may need stronger ratio/threshold.");
            }
            else
            {
                duckCheck = new("#4b", "BGM ducked under voice -10 dB", "automatic", null,
                    "voice − BGM ≥ 9 dB", "ebur128 failed on one of the stems",
                    "Re-render voice-only and bgm-only stems and retry.");
            }
        }
        else
        {
            duckCheck = new("#4b", "BGM ducked under voice -10 dB", "automatic", null,
                "voice − BGM ≥ 9 dB during dialogue",
                "BGM in mix but no voice/BGM stems supplied",
                "Pass voiceTrackPath + bgmTrackPath in /verify, or set hasBgm=false if BGM is absent.");
        }
        checks.Add(duckCheck);

        // #5 video duration equality.
        var probedDur = await ProbeDurationSecAsync(req.VideoPath, ct);
        var planSum = manifest.Plan.Shots.Sum(s => s.DurationSec);
        var durOk = probedDur is double d
                    && Math.Abs(d - req.ExpectedDurationSec) <= 1.0
                    && Math.Abs(d - planSum)               <= 1.0;
        checks.Add(new("#5", "Voice == video == sum(shot durations)", "automatic", durOk,
            $"≈ {req.ExpectedDurationSec:F1}s (plan sum {planSum:F1}s)",
            probedDur?.ToString("F2", CultureInfo.InvariantCulture) + "s" ?? "ffprobe failed",
            probedDur is null ? "Install ffprobe on PATH." : null));

        // #6 reproducible byte-identical hash.
        var sha = await ComputeSha256Async(req.VideoPath, ct);
        AcceptanceCheck hashCheck;
        if (!string.IsNullOrWhiteSpace(req.RerunVideoPath) && File.Exists(req.RerunVideoPath))
        {
            var sha2 = await ComputeSha256Async(req.RerunVideoPath!, ct);
            var ok = sha is not null && sha == sha2;
            hashCheck = new("#6", "mp4 byte-identical on rerun", "automatic", ok,
                "sha256(run1) == sha256(run2)",
                ok ? sha! : $"run1={sha} run2={sha2}",
                ok ? null : "Re-render produced a different bitstream — chase non-determinism.");
        }
        else
        {
            hashCheck = new("#6", "mp4 byte-identical on rerun", "automatic", null,
                "sha256(run1) == sha256(run2)",
                sha is null ? "n/a" : $"sha256(run1)={sha[..16]}…",
                "Pass rerunVideoPath in /verify to compare.");
        }
        checks.Add(hashCheck);

        // #7 zero paid creative API calls.
        checks.Add(new("#7", "Zero paid creative API calls", "automatic", req.PaidApiCallCount == 0,
            "0", req.PaidApiCallCount.ToString(CultureInfo.InvariantCulture),
            req.PaidApiCallCount == 0 ? null : "CostLedger reports paid creative calls -- inspect ProvenanceEntries."));

        // #8 render time.
        checks.Add(BoolFromMetric("#8", "Render time <=60 min on laptop",
            req.RenderElapsedMin, threshold: 60.0, comparison: "<=",
            expected: "<= 60 min",
            note: req.RenderElapsedMin is null
                ? "Pass renderElapsedMin in /verify request."
                : null));

        // #9 manual user-watch acceptance.
        checks.Add(new("#9", "User watches and confirms genre", "manual", null,
            "operator confirmation",
            "pending",
            "POST /api/firstmovie/manual-accept once you have watched."));

        var auto      = checks.Where(c => c.Kind == "automatic").ToArray();
        var autoPass  = auto.Count(c => c.Passed == true);
        var autoTotal = auto.Length;
        var pending   = checks.Count(c => c.Passed is null);
        var allOk     = checks.All(c => c.Passed == true);

        var report = new AcceptanceReport(
            ScriptId:        manifest.ScriptId,
            VideoPath:       req.VideoPath,
            VideoSha256:     sha,
            Checks:          checks,
            AutomaticPassed: autoPass,
            AutomaticTotal:  autoTotal,
            ManualPending:   pending,
            AllPassed:       allOk,
            VerifiedAtUtc:   DateTime.UtcNow.ToString("O"));

        Directory.CreateDirectory(_opts.OutputRoot);
        await File.WriteAllTextAsync(
            Path.Combine(_opts.OutputRoot, "acceptance.json"),
            JsonSerializer.Serialize(report, JsonOpts), ct);

        _log.LogInformation("M.1 acceptance: auto={Pass}/{Total} pending={Pending} allPassed={All}",
            autoPass, autoTotal, pending, allOk);

        return report;
    }

    // ── helpers ────────────────────────────────────────────────────────

    private static AcceptanceCheck BoolFromMetric(string id, string title, double? value,
                                                  double threshold, string comparison,
                                                  string expected, string? note)
    {
        bool? passed = value is null
            ? null
            : comparison switch
            {
                ">=" => value >= threshold,
                "<=" => value <= threshold,
                _    => null
            };
        return new(id, title, "automatic", passed, expected,
            value?.ToString("F3", CultureInfo.InvariantCulture) ?? "not measured",
            note);
    }

    private static async Task<string?> ComputeSha256Async(string path, CancellationToken ct)
    {
        if (!File.Exists(path)) return null;
        await using var fs = File.OpenRead(path);
        using var sha = SHA256.Create();
        var bytes = await sha.ComputeHashAsync(fs, ct);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static async Task<double?> ProbeDurationSecAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path)) return null;
        var psi = new ProcessStartInfo("ffprobe",
            $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{path}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return null;
            var stdout = await p.StandardOutput.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            return double.TryParse(stdout.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static async Task<double?> MeasureIntegratedLufsAsync(string wavPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("ffmpeg",
            $"-hide_banner -nostats -i \"{wavPath}\" -af ebur128=peak=true -f null -")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return null;
            var stderr = await p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            // ffmpeg ebur128 prints "    I:   -14.2 LUFS" in the summary block.
            var marker = "    I:";
            var idx = stderr.LastIndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) return null;
            var line = stderr.Substring(idx + marker.Length).Split('\n')[0];
            var token = line.Replace("LUFS", "").Trim();
            return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
