// Cinema OS Phase X · KAN-25 (Story 6) — Phase Y honest-fallback tier guard
// + pending-render ledger.
//
// Hard rule (locked decision, CINEMATIC_OS_PHASE_X_Y_PLAN.md §0.1 row 8):
// "No paid creative APIs ever. Cloud (Phase Y) is rented compute only —
// never a creative service."
//
// PremiumCloud requests must NEVER silently downgrade. When prerequisites
// are not met:
//   - the controller returns 202 Accepted with a queued-payload body, AND
//   - an entry is appended to `pending-render.json` (idempotent on identical
//     request hash, survives restart).
// When prerequisites are met, the dispatcher calls the configured
// `PhaseY:CloudFarm:Endpoint`. The remote MotionService implementation is
// out of scope for this story — the dispatcher seam is.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SharedLibrary.FirstMovie;

namespace OrchestratorService.Services.FirstMovie;

/// <summary>
/// KAN-25 — Decides whether a `PremiumCloud` render request can proceed.
/// Prerequisites: <c>PHASE_Y_HARDWARE_ONLINE=true</c> AND
/// <c>PhaseY:CloudFarm:Endpoint</c> populated.
/// </summary>
public interface IPhaseYTierGuard
{
    PhaseYGuardDecision Evaluate(FirstMovieRenderRequest request);
}

public sealed record PhaseYGuardDecision(
    bool AllowProceed,
    bool ShouldQueue,
    string? Reason,
    string? OperatorAction,
    string? CloudFarmEndpoint);

public sealed class PhaseYTierGuard : IPhaseYTierGuard
{
    public const string EnvVarName = "PHASE_Y_HARDWARE_ONLINE";
    public const string ConfigKey = "PhaseY:CloudFarm:Endpoint";

    private readonly IConfiguration _config;
    private readonly Func<string?, string?> _envReader;

    public PhaseYTierGuard(IConfiguration config) : this(config, Environment.GetEnvironmentVariable) { }

    /// <summary>Test seam — supply a deterministic env reader.</summary>
    public PhaseYTierGuard(IConfiguration config, Func<string?, string?> envReader)
    {
        _config = config;
        _envReader = envReader;
    }

    public PhaseYGuardDecision Evaluate(FirstMovieRenderRequest request)
    {
        // Standard / PremiumLocal pass through unconditionally — no Phase Y
        // hardware involved.
        var tier = request.RenderTier ?? RenderTier.Standard;
        if (tier != RenderTier.PremiumCloud)
        {
            return new PhaseYGuardDecision(
                AllowProceed: true,
                ShouldQueue: false,
                Reason: null,
                OperatorAction: null,
                CloudFarmEndpoint: null);
        }

        var hardwareOnlineRaw = _envReader(EnvVarName);
        var endpoint = _config[ConfigKey];
        var hardwareOnline =
            string.Equals(hardwareOnlineRaw?.Trim(), "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(hardwareOnlineRaw?.Trim(), "1",    StringComparison.OrdinalIgnoreCase);
        var endpointConfigured = !string.IsNullOrWhiteSpace(endpoint);

        if (hardwareOnline && endpointConfigured)
        {
            return new PhaseYGuardDecision(
                AllowProceed: true,
                ShouldQueue: false,
                Reason: null,
                OperatorAction: null,
                CloudFarmEndpoint: endpoint);
        }

        var reason = !hardwareOnline ? "phase-y-hardware-not-online"
                                     : "phase-y-endpoint-not-configured";
        var action = !hardwareOnline
            ? "Bring up the Phase Y render farm (RunPod A100/H100 or owned RTX 4090/5090), then set PHASE_Y_HARDWARE_ONLINE=true on the orchestrator host. Re-submit the queued render entry from pending-render.json after the hardware is verified."
            : "Configure PhaseY:CloudFarm:Endpoint in appsettings (or the corresponding environment variable) to point at the Phase Y MotionService base URL, then re-submit the queued render entry from pending-render.json.";

        return new PhaseYGuardDecision(
            AllowProceed: false,
            ShouldQueue: true,
            Reason: reason,
            OperatorAction: action,
            CloudFarmEndpoint: null);
    }
}

/// <summary>
/// KAN-25 — Append-only ledger of Phase Y render requests that could not
/// proceed because hardware was offline. Idempotent: a re-submission of an
/// identical request (same RequestHash) is recognised and not duplicated.
/// Survives orchestrator restart — the ledger is on disk at
/// <c>{OutputRoot}/pending-render.json</c>.
/// </summary>
public interface IPhaseYPendingLedger
{
    /// <summary>Append (or recognise existing) entry. Returns the persisted entry.</summary>
    Task<PhaseYPendingEntry> AppendAsync(FirstMovieRenderRequest request, PhaseYGuardDecision decision, CancellationToken ct);
    /// <summary>Read full ledger for inspection / re-submission.</summary>
    Task<IReadOnlyList<PhaseYPendingEntry>> ListAsync(CancellationToken ct);
}

public sealed record PhaseYPendingEntry(
    [property: JsonPropertyName("requestHash")]    string RequestHash,
    [property: JsonPropertyName("queuedAtUtc")]    string QueuedAtUtc,
    [property: JsonPropertyName("renderTier")]     string RenderTier,
    [property: JsonPropertyName("reason")]         string Reason,
    [property: JsonPropertyName("operatorAction")] string OperatorAction,
    [property: JsonPropertyName("requestPayload")] string RequestPayload);

public sealed class PhaseYPendingLedger : IPhaseYPendingLedger
{
    private static readonly JsonSerializerOptions LedgerOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly FirstMovieOptions _opts;
    private readonly ILogger<PhaseYPendingLedger> _log;
    private readonly Func<DateTime> _utcNow;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public PhaseYPendingLedger(IOptions<FirstMovieOptions> opts, ILogger<PhaseYPendingLedger> log)
        : this(opts, log, () => DateTime.UtcNow) { }

    /// <summary>Test seam — supply a deterministic clock.</summary>
    public PhaseYPendingLedger(IOptions<FirstMovieOptions> opts, ILogger<PhaseYPendingLedger> log, Func<DateTime> utcNow)
    {
        _opts = opts.Value;
        _log = log;
        _utcNow = utcNow;
    }

    public async Task<PhaseYPendingEntry> AppendAsync(FirstMovieRenderRequest request, PhaseYGuardDecision decision, CancellationToken ct)
    {
        if (!decision.ShouldQueue)
            throw new InvalidOperationException("PhaseYPendingLedger.AppendAsync called with a non-queue decision.");

        Directory.CreateDirectory(_opts.OutputRoot);
        var path = Path.Combine(_opts.OutputRoot, "pending-render.json");

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var entries = await ReadInternalAsync(path, ct).ConfigureAwait(false);
            var requestPayload = JsonSerializer.Serialize(request, LedgerOpts);
            var hash = Sha256(requestPayload);

            var existing = entries.FirstOrDefault(e => e.RequestHash == hash);
            if (existing is not null)
            {
                _log.LogInformation(
                    "KAN-25 Phase Y pending ledger: idempotent re-submission recognised (hash={Hash}).", hash);
                return existing;
            }

            var entry = new PhaseYPendingEntry(
                RequestHash:    hash,
                QueuedAtUtc:    _utcNow().ToString("O"),
                RenderTier:     (request.RenderTier ?? RenderTier.Standard).ToString(),
                Reason:         decision.Reason ?? "unknown",
                OperatorAction: decision.OperatorAction ?? string.Empty,
                RequestPayload: requestPayload);

            var newList = entries.Append(entry).ToList();
            await WriteAtomicAsync(path, JsonSerializer.Serialize(newList, LedgerOpts), ct).ConfigureAwait(false);
            _log.LogWarning(
                "KAN-25 Phase Y pending ledger: queued (hash={Hash} reason={Reason}).", hash, entry.Reason);
            return entry;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<PhaseYPendingEntry>> ListAsync(CancellationToken ct)
    {
        var path = Path.Combine(_opts.OutputRoot, "pending-render.json");
        return await ReadInternalAsync(path, ct).ConfigureAwait(false);
    }

    private static async Task<List<PhaseYPendingEntry>> ReadInternalAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path)) return new();
        var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json)) return new();
        return JsonSerializer.Deserialize<List<PhaseYPendingEntry>>(json, LedgerOpts) ?? new();
    }

    private static string Sha256(string s)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(s));
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    private static async Task WriteAtomicAsync(string path, string contents, CancellationToken ct)
    {
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, contents, ct).ConfigureAwait(false);
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }
}
