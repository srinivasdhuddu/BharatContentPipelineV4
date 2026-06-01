using System.Threading;
using System.Threading.Tasks;

namespace OrchestratorService.Stages;

/// <summary>
/// RCOS-INFRA-2 — One CinemaOS subdomain probe (Ns <c>cinema.&lt;axis&gt;.&lt;sub&gt;</c>).
/// Each probe invokes its subdomain's primitive deterministically from
/// (jobId, seed, kernelTraceId) and reports a Blake2b-256 hex digest of
/// the output plus a reason-trace string echoing the subdomain Ns.
///
/// <para>
/// Probes are pure functions on (jobId, seed, kernelTraceId): two calls
/// with identical inputs MUST produce byte-equal results. Probes MUST NOT
/// touch I/O — persistence is the runner's job via <c>IReceiptBus</c>.
/// </para>
/// </summary>
public interface ICinemaOsSubdomainProbe
{
    /// <summary>Subdomain folder name (e.g. "World", "Music"). Used as the receipt Axis.</summary>
    string Axis { get; }

    /// <summary>Subdomain reason-trace namespace (e.g. "cinema.world.tick").</summary>
    string Ns { get; }

    /// <summary>Canonical execution order across the 10 subdomains (alphabetical, 0-based).</summary>
    int Order { get; }

    Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct);
}

/// <summary>
/// Result of one probe: deterministic Blake2b-256 hex digest of the
/// primitive's output, plus a reason-trace string and a probe-mode tag
/// declaring whether the digest is a real canonical hash of the
/// primitive's output (<c>"primitive-canonical"</c>) or a Blake2b over a
/// string fingerprint of the output (<c>"output-fingerprint"</c>) for
/// primitives whose output type does not yet expose a
/// canonical-JSON helper.
/// </summary>
public sealed record CinemaOsSubdomainProbeResult(
    string OutputDigestBlake2b,
    string Reason,
    string ProbeMode);
