// RCOS-L5.5 (KAN-366) — /api/reflection controller.
//
// Pre-render Reflective Cinema Intelligence surface. The orchestrator's
// public face for the RCI primitive in
// <c>SharedLibrary.Narrative.Reflection.ReflectiveCinemaIntelligence</c>.
//
// Two endpoints:
//
//   GET  /api/reflection/{jobId}
//       List every signed cinema.rcos.reflection.v1 receipt persisted for
//       the given jobId. Pure read; never mutates.
//
//   POST /api/reflection/run
//       Body: ReflectionRunRequest = sealed MultiPassCompileResult JSON
//       projected onto a lean DTO (only the fields RCI actually needs)
//       + optional threshold. Runs the pure analyzer, signs the report
//       with the charter triple, persists it through IReceiptBus, and
//       returns the signed receipt + the canonical render-gate verdict.
//
// Ns: cinema.rcos.reflect.api

using Microsoft.AspNetCore.Authorization;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Narrative.Compiler;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Reflection;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Receipts;
using SharedLibrary.Security;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/reflection")]
public sealed class ReflectionController : ControllerBase
{
    private const string Ns = "cinema.rcos.reflect.api";
    private const int DefaultThreshold = 60;

    private readonly IReceiptBus _bus;
    private readonly IKeyProvider _keyProvider;

    public ReflectionController(IReceiptBus bus, IKeyProvider keyProvider)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _keyProvider = keyProvider ?? throw new ArgumentNullException(nameof(keyProvider));
    }

    /// <summary>
    /// Lean DTO mirroring the subset of <see cref="MultiPassCompileResult"/>
    /// that the pure RCI analyzer reads. Lets callers send only the data
    /// the analyzer actually examines.
    /// </summary>
    public sealed record ReflectionBeatDto(
        string Id,
        string SceneId,
        int OrderInScene,
        int DurationSeconds,
        string Emotion,
        IReadOnlyList<string>? CharacterIds);

    public sealed record ReflectionRunRequest(
        string JobId,
        string PlanId,
        string SceneId,
        long Seed,
        int? Threshold,
        string ReflectedAtUtcIso,
        long DurationMs,
        IReadOnlyList<ReflectionBeatDto> Beats);

    public sealed record ReflectionRunResponse(
        string Ns,
        ReflectionReceipt Receipt,
        bool VerifiedAfterSign);

    [HttpGet("{jobId}")]
    public async Task<IActionResult> List(string jobId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(jobId)) return BadRequest(new { ns = Ns, reason = "jobId empty" });
        var envelopes = await _bus.ListAsync(jobId, ct).ConfigureAwait(false);
        var receipts = new List<ReflectionReceipt>();
        var opts = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
        foreach (var env in envelopes)
        {
            if (!string.Equals(env.Schema, ReflectionReceiptSigner.Schema, StringComparison.Ordinal)) continue;
            try
            {
                var r = JsonSerializer.Deserialize<ReflectionReceipt>(env.CanonicalJson, opts);
                if (r is not null) receipts.Add(r);
            }
            catch (JsonException) { /* skip malformed; bus is content-addressed so corruption is observable elsewhere */ }
        }
        return Ok(new { ns = Ns, jobId, count = receipts.Count, receipts });
    }

    [HttpPost("run")]
    public async Task<IActionResult> Run([FromBody] ReflectionRunRequest req, CancellationToken ct)
    {
        if (req is null) return BadRequest(new { ns = Ns, reason = "body null" });
        if (string.IsNullOrWhiteSpace(req.JobId)) return BadRequest(new { ns = Ns, reason = "jobId empty" });
        if (string.IsNullOrWhiteSpace(req.SceneId)) return BadRequest(new { ns = Ns, reason = "sceneId empty" });
        if (req.Beats is null || req.Beats.Count == 0)
            return BadRequest(new { ns = Ns, reason = "beats empty" });
        int threshold = req.Threshold ?? DefaultThreshold;
        if (threshold < 0 || threshold > 100)
            return BadRequest(new { ns = Ns, reason = "threshold must be in [0,100]" });

        // Project DTO beats onto the real Beat record. Only fields RCI reads
        // are populated; everything else is benign defaults. The analyzer is
        // a pure read, so this projection is faithful.
        var beats = new List<Beat>(req.Beats.Count);
        foreach (var b in req.Beats)
        {
            if (string.IsNullOrWhiteSpace(b.Id)) return BadRequest(new { ns = Ns, reason = "beat id empty" });
            if (b.DurationSeconds <= 0) return BadRequest(new { ns = Ns, reason = $"beat {b.Id} duration must be > 0" });
            beats.Add(new Beat(
                Id: b.Id,
                SceneId: b.SceneId,
                OrderInScene: b.OrderInScene,
                Kind: BeatKind.Visual,
                DurationSeconds: b.DurationSeconds,
                Emotion: (b.Emotion ?? string.Empty).ToLowerInvariant(),
                CharacterIds: (b.CharacterIds ?? Array.Empty<string>()).ToImmutableArray(),
                DialogueText: null,
                ActionDescription: null,
                VisualDescription: null,
                NarrativeNodeId: null));
        }

        // Build a minimal MultiPassCompileResult shell so the pure analyzer
        // signature stays stable. Only Beats, SceneId, PlanId, JobId, Seed
        // are read.
        var result = new MultiPassCompileResult(
            JobId: req.JobId,
            PlanId: req.PlanId ?? string.Empty,
            SceneId: req.SceneId,
            StyleProfileName: string.Empty,
            Seed: req.Seed,
            Beats: beats,
            Shots: Array.Empty<Shot>(),
            AudioCues: Array.Empty<AudioCue>(),
            TotalDurationSeconds: beats.Sum(b => b.DurationSeconds),
            CompiledAtUtcIso: req.ReflectedAtUtcIso,
            DurationMs: req.DurationMs,
            PassFingerprints: Array.Empty<(string, int, int, int, string, string)>());

        var report = ReflectiveCinemaIntelligence.Instance.Reflect(result, threshold);
        var unsigned = ReflectionReceiptSigner.From(report, req.ReflectedAtUtcIso, req.DurationMs);
        var keys = _keyProvider.GetReceiptSigningKeys();
        var signed = ReflectionReceiptSigner.Sign(unsigned, keys.D, keys.E, keys.N);
        bool verified = ReflectionReceiptSigner.Verify(signed, keys.E, keys.N);

        // Persist through IReceiptBus so it appears in /api/receipts/{jobId},
        // the /forge SSE stream, /replay, and the /world dashboard.
        var canonical = ReflectionReceiptSigner.CanonicalJson(signed);
        var envelope = new ReceiptEnvelope(
            Schema: ReflectionReceiptSigner.Schema,
            JobId: req.JobId,
            Hash: signed.ContentHashBlake2b,
            SignatureHex: signed.SignatureHex,
            SignedAtUtcIso: req.ReflectedAtUtcIso,
            CanonicalJson: System.Text.Encoding.UTF8.GetString(canonical));
        await _bus.PublishAsync(envelope, ct).ConfigureAwait(false);

        return Ok(new ReflectionRunResponse(Ns, signed, verified));
    }
}
