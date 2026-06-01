using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SharedLibrary.Receipts;

namespace OrchestratorService.Stages;

/// <summary>
/// RCOS-INFRA-2 — Wires the 10 CinemaOS subdomain probes into the live
/// orchestrator job path. On every real <c>POST /api/orchestrator/jobs</c>,
/// <see cref="RunAsync"/> is invoked exactly once. It runs all probes in
/// canonical alphabetical order (Ccg → Cpf → Cvs → Eci → Field → Music
/// → Pcr → Reflect → Symbol → World), signs each probe result as a
/// <see cref="CinemaOsSubdomainReceipt"/>, and publishes the 10 envelopes
/// via <see cref="IReceiptBus"/>.
///
/// <para>
/// Best-effort: a probe throw is caught, logged at Warning, and the
/// corresponding receipt is still emitted with a truthful failure
/// reason so the bus reflects reality. The runner itself never throws
/// out into the calling job path — a CinemaOS misfire MUST NOT fail
/// real production work.
/// </para>
/// </summary>
public sealed class CinemaOsSubdomainRunner
{
    private const string Ns = "cinema.rcos.infra2";

    private readonly IReadOnlyList<ICinemaOsSubdomainProbe> _probes;
    private readonly IReceiptBus _bus;
    private readonly SharedLibrary.Security.IKeyProvider _keyProvider;
    private readonly ILogger<CinemaOsSubdomainRunner> _logger;

    public CinemaOsSubdomainRunner(
        IEnumerable<ICinemaOsSubdomainProbe> probes,
        IReceiptBus bus,
        SharedLibrary.Security.IKeyProvider keyProvider,
        ILogger<CinemaOsSubdomainRunner> logger)
    {
        _probes = probes.OrderBy(p => p.Order).ThenBy(p => p.Axis, StringComparer.Ordinal).ToArray();
        _bus = bus;
        _keyProvider = keyProvider;
        _logger = logger;
    }

    /// <summary>
    /// Run all 10 subdomain probes, sign + publish one receipt per probe.
    /// Returns the number of receipts successfully published.
    /// </summary>
    public async Task<int> RunAsync(string jobId, long seed, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(jobId)) return 0;

        var kernelTraceId = $"rcos-infra2:{jobId}";
        int published = 0;

        foreach (var probe in _probes)
        {
            ct.ThrowIfCancellationRequested();

            CinemaOsSubdomainProbeResult result;
            try
            {
                result = await probe.ProbeAsync(jobId, seed, kernelTraceId, ct).ConfigureAwait(false);
            }
            catch (Exception probeEx)
            {
                _logger.LogWarning(probeEx,
                    "{Ns} probe threw. Axis={Axis} Ns={ProbeNs} JobId={JobId}",
                    Ns, probe.Axis, probe.Ns, jobId);
                // Truthful failure receipt: zero-digest, reason names the throw.
                result = new CinemaOsSubdomainProbeResult(
                    OutputDigestBlake2b: new string('0', 64),
                    Reason: $"{probe.Ns}.probe.threw={probeEx.GetType().Name}.seed={seed}.trace={kernelTraceId}",
                    ProbeMode: "probe-threw");
            }

            try
            {
                var unsigned = new CinemaOsSubdomainReceipt(
                    Schema: CinemaOsSubdomainReceiptSigner.Schema,
                    JobId: jobId,
                    Axis: probe.Axis,
                    Ns: probe.Ns,
                    Order: probe.Order,
                    KernelTraceId: kernelTraceId,
                    Seed: seed,
                    ProbeMode: result.ProbeMode,
                    OutputDigestBlake2b: result.OutputDigestBlake2b,
                    Reason: result.Reason,
                    ExecutedAtUtcIso: DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    ContentHashBlake2b: string.Empty,
                    SignatureHex: string.Empty);

                var keys = _keyProvider.GetReceiptSigningKeys();
                var signed = CinemaOsSubdomainReceiptSigner.Sign(
                    unsigned, keys.D, keys.E, keys.N);

                var canonicalJson = System.Text.Encoding.UTF8.GetString(
                    CinemaOsSubdomainReceiptSigner.CanonicalJson(signed));

                var envelope = new ReceiptEnvelope(
                    Schema: signed.Schema,
                    JobId: signed.JobId,
                    Hash: signed.ContentHashBlake2b,
                    SignatureHex: signed.SignatureHex,
                    SignedAtUtcIso: signed.ExecutedAtUtcIso,
                    CanonicalJson: canonicalJson);

                await _bus.PublishAsync(envelope, ct).ConfigureAwait(false);
                published++;
            }
            catch (Exception publishEx)
            {
                _logger.LogWarning(publishEx,
                    "{Ns} publish failed (non-fatal). Axis={Axis} JobId={JobId}",
                    Ns, probe.Axis, jobId);
            }
        }

        _logger.LogInformation(
            "{Ns} ran {Published}/{Total} subdomain receipts for JobId={JobId} Seed={Seed}",
            Ns, published, _probes.Count, jobId, seed);

        return published;
    }
}
