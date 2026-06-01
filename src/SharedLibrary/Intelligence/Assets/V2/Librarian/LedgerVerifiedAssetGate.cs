// Bharat Cinema OS · E6.A5 — Ledger-verified asset gate.
//
// Pure-static. Wraps a GlobalLibrarian.ResolveBatch ResolutionTrace
// and verifies every Resolved/Generated entry's on-disk bytes against
// its signed AssetImportReceipt sidecar (when present). Entries whose
// bytes have been tampered with — or whose sidecar JSON has been
// tampered with — are demoted to Blocked with Ns-stamped reason.
//
// Entries without a sidecar pass through untouched. Backward-compat
// is preserved: rendered dispatchers that don't yet emit sidecars
// see identical traces. When RUN_ASSET_LIBRARY_REAL=1 is the convention
// for the caller, every real-corpus asset MUST carry a sidecar and any
// tamper → Blocked.

using System;
using System.Collections.Immutable;
using System.Numerics;
using SharedLibrary.Intelligence.Assets.V2.Ingest;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Librarian;

public static class LedgerVerifiedAssetGate
{
    public const string Ns = "cinema.assets.real.gate";

    /// <summary>
    /// Apply the ledger-verify gate to a resolution trace.
    /// </summary>
    /// <param name="trace">Trace from GlobalLibrarian.ResolveBatch.</param>
    /// <param name="candidateAbsolutePath">
    /// Resolves each <see cref="AssetCandidate"/> to its on-disk
    /// absolute path. Return null to skip verification for an entry
    /// (e.g. the candidate is virtual / has no sidecar).
    /// </param>
    /// <param name="eExp">RSA public exponent.</param>
    /// <param name="n">RSA modulus.</param>
    public static ResolutionTrace Apply(
        ResolutionTrace trace,
        Func<AssetCandidate, string?> candidateAbsolutePath,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentNullException.ThrowIfNull(candidateAbsolutePath);
        if (trace.Entries.IsDefault) throw new ArgumentException($"{Ns}|trace-entries-default", nameof(trace));

        var builder = ImmutableArray.CreateBuilder<ResolutionTraceEntry>(trace.Entries.Length);
        var resolved = 0;
        var generated = 0;
        var blocked = 0;
        var refused = 0;
        var demoted = 0;

        foreach (var entry in trace.Entries)
        {
            ResolutionTraceEntry next = entry switch
            {
                ResolutionTraceEntry.Resolved r =>
                    VerifyOrDemote(r, r.Spec, r.Candidate, candidateAbsolutePath, eExp, n, ref demoted),
                ResolutionTraceEntry.Generated g =>
                    VerifyOrDemote(g, g.Spec, g.Candidate, candidateAbsolutePath, eExp, n, ref demoted),
                _ => entry,
            };

            switch (next)
            {
                case ResolutionTraceEntry.Resolved: resolved++; break;
                case ResolutionTraceEntry.Generated: generated++; break;
                case ResolutionTraceEntry.Blocked: blocked++; break;
                case ResolutionTraceEntry.FactoryRefused: refused++; break;
            }
            builder.Add(next);
        }

        var batchReason = $"{Ns}: gated (n={trace.Entries.Length}, demoted={demoted}, " +
                          $"resolved={resolved}, generated={generated}, " +
                          $"blocked={blocked}, factoryRefused={refused})";

        return new ResolutionTrace(
            Entries: builder.ToImmutable(),
            ResolvedCount: resolved,
            GeneratedCount: generated,
            BlockedCount: blocked,
            FactoryRefusedCount: refused,
            Reason: batchReason);
    }

    private static ResolutionTraceEntry VerifyOrDemote(
        ResolutionTraceEntry original,
        AssetSearchSpec spec,
        AssetCandidate candidate,
        Func<AssetCandidate, string?> resolver,
        BigInteger eExp,
        BigInteger n,
        ref int demoted)
    {
        var absPath = resolver(candidate);
        if (string.IsNullOrWhiteSpace(absPath))
        {
            // No path supplied → backward-compat: pass through.
            return original;
        }
        var sidecar = AssetIngestPipeline.SidecarPath(absPath);
        if (!System.IO.File.Exists(sidecar))
        {
            // Asset is not under the real-corpus regime → pass through.
            return original;
        }
        bool ok = AssetIngestPipeline.Verify(absPath, eExp, n);
        if (ok)
        {
            // Augment Reason with verification stamp; keep variant intact.
            return original switch
            {
                ResolutionTraceEntry.Resolved r => r with
                {
                    Reason = $"{r.Reason} | {Ns}: ledger-verified",
                },
                ResolutionTraceEntry.Generated g => g with
                {
                    Reason = $"{g.Reason} | {Ns}: ledger-verified",
                },
                _ => original,
            };
        }
        demoted++;
        return new ResolutionTraceEntry.Blocked(
            spec,
            Reason: $"{Ns}: ledger-verify-failed (path={absPath}, name={candidate.Name})");
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
