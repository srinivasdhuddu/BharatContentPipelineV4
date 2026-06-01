// Cinema OS Phase X · M.1 (KAN-9) — First Real Movie Producer.
//
// Drives the canonical Krishna/Arjuna script through:
//   1. ScriptAnalyzerService -> /api/analyzer/analyze
//   2. MotionDirectorService -> /api/director/plan
//   3. Persists a FirstMovieManifest (manifest.json) into the configured
//      output directory. The manifest carries the deterministic
//      cognitiveBundleHash and the full ShotPlan, which is the only input
//      the downstream render leg (CinematicRenderService + sidecars) needs
//      to produce the actual mp4. Same script + same overrides -> same
//      manifest -> same render -> byte-identical mp4 (KAN-9 DoD #6).

using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;

namespace OrchestratorService.Services.FirstMovie;

public sealed class FirstMovieOptions
{
    /// <summary>Absolute path where manifest.json + acceptance.json land.</summary>
    public string OutputRoot { get; set; } = "C:\\BharatPipeline\\firstmovie";

    /// <summary>Base URL of the gateway (Ocelot) -- used to reach analyzer + director.</summary>
    public string GatewayBaseUrl { get; set; } = "http://apigateway:8080";

    /// <summary>
    /// KAN-27 (Cinematic3D) — root directory containing pre-rigged character
    /// .blend files. The dispatcher resolves <c>{characterId}.rigged.blend</c>
    /// here. Operator handoff: populate via RiggingService /rig/auto-rig
    /// before runtime. Tests can point this at a temp dir.
    /// </summary>
    public string RiggingAssetsRoot { get; set; } = "/app/media/firstmovie/rigging";

    /// <summary>
    /// KAN-30 (TalkingCharacter3D) — internal RiggingService base URL forwarded
    /// to LipSyncService /lipsync/3d so the rigged-viseme pipeline can reach the
    /// rigging sidecar (Auto-Rig Pro / jaw-bone driver / Eevee Next bake).
    /// </summary>
    public string RiggingServiceUrl { get; set; } = "http://riggingservice:8080";

    /// <summary>
    /// KAN-30 — soft drift threshold (ms). Server-side gate is 100 ms; we mark
    /// shots between this threshold and 100 ms as <c>qc="warning"</c> so the
    /// reviewer sees them, without silently degrading. Per Jira: drift &gt; 60 ms.
    /// </summary>
    public double LipSyncDriftWarnMs { get; set; } = 60.0;
}

public interface IFirstMovieProducer
{
    Task<FirstMovieProduceResponse> ProduceAsync(FirstMovieRequest request, CancellationToken ct);
    FirstMovieScriptBundle GetCanonicalScript();
}

public sealed class FirstMovieProducer : IFirstMovieProducer
{
    private readonly HttpClient _http;
    private readonly FirstMovieOptions _opts;
    private readonly ILogger<FirstMovieProducer> _log;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never
    };

    public FirstMovieProducer(HttpClient http, IOptions<FirstMovieOptions> opts, ILogger<FirstMovieProducer> log)
    {
        _http = http;
        _opts = opts.Value;
        _log = log;
        if (_http.BaseAddress is null)
            _http.BaseAddress = new Uri(_opts.GatewayBaseUrl);
    }

    public FirstMovieScriptBundle GetCanonicalScript() => CanonicalScript.Bundle;

    public async Task<FirstMovieProduceResponse> ProduceAsync(FirstMovieRequest request, CancellationToken ct)
    {
        var bundle = GetCanonicalScript();
        _log.LogInformation("M.1 First-movie produce: scriptId={ScriptId} beats={Beats} target={Target}s tier={Tier}",
            bundle.ScriptId, bundle.Beats.Count, request.TargetDurationSec, request.RenderTier);

        // Step 1 — Analyzer.
        var analyzeBody = new { scriptId = bundle.ScriptId, beats = bundle.Beats };
        var analyzeRes = await _http.PostAsJsonAsync("/api/analyzer/analyze", analyzeBody, ct);
        analyzeRes.EnsureSuccessStatusCode();
        var analyzePayload = await analyzeRes.Content.ReadFromJsonAsync<AnalyzeEnvelope>(JsonOpts, ct)
            ?? throw new InvalidOperationException("Analyzer returned an empty body.");
        var analysis = analyzePayload.Analysis
            ?? throw new InvalidOperationException("Analyzer payload missing 'analysis'.");

        // Step 2 — Director.
        var planBody = new { scriptId = bundle.ScriptId, beats = bundle.Beats, analysis, overrides = (object?)null };
        var planRes = await _http.PostAsJsonAsync("/api/director/plan", planBody, ct);
        planRes.EnsureSuccessStatusCode();
        var planPayload = await planRes.Content.ReadFromJsonAsync<PlanEnvelope>(JsonOpts, ct)
            ?? throw new InvalidOperationException("Director returned an empty body.");
        var plan = planPayload.Plan
            ?? throw new InvalidOperationException("Director payload missing 'plan'.");

        // Step 3 — Persist manifest.
        Directory.CreateDirectory(_opts.OutputRoot);
        var manifest = new FirstMovieManifest(
            ScriptId:            bundle.ScriptId,
            PlanId:              plan.PlanId,
            CognitiveBundleHash: plan.CognitiveBundleHash,
            RenderTier:          request.RenderTier,
            TotalDurationSec:    plan.TotalDurationSec,
            ShotCount:           plan.Shots.Count,
            Plan:                plan,
            Analysis:            analysis,
            // Deterministic timestamp: derived from the cognitive bundle hash so
            // reruns produce a byte-identical manifest. Real wall-clock is
            // captured separately in the orchestrator audit log.
            CreatedAtUtc:        DeterministicCreatedAt(plan.CognitiveBundleHash));

        var manifestPath = Path.Combine(_opts.OutputRoot, "manifest.json");
        await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(manifest, JsonOpts), ct);

        _log.LogInformation("M.1 manifest persisted: {Path} planId={PlanId} hash={Hash}",
            manifestPath, plan.PlanId, plan.CognitiveBundleHash);

        return new FirstMovieProduceResponse(manifest, manifestPath);
    }

    private static string DeterministicCreatedAt(string hash)
    {
        // First 8 hex chars -> uint -> seconds offset from a fixed epoch.
        // This keeps the manifest byte-stable across reruns for the same plan.
        var n = Convert.ToUInt32(hash.AsSpan(0, 8).ToString(), 16);
        var epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return epoch.AddSeconds(n % 31_536_000).ToString("O");
    }

    private sealed record AnalyzeEnvelope(ScriptAnalysis? Analysis);
    private sealed record PlanEnvelope(ShotPlan? Plan);
}
