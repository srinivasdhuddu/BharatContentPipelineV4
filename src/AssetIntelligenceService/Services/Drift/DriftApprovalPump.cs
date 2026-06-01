// ALS2-4 — Drift approval pump.
//
// Hosted background service that polls the IDriftApprovalResolver every
// {Interval} for proposals where OperatorVerdict='Approved' AND
// ResolvedAssetId IS NULL, and pipes each one into IAssetPredictiveQueue.
//
// Locked properties:
//   • APPROVED-ONLY — never enqueues Pending or Rejected proposals.
//     Operator approval still gates; this is just the projection.
//   • RETRY-SAFE — a transient enqueue exception leaves the proposal in
//     ApprovedAndUnresolved (we never stamp ResolvedAssetId here), so the
//     next tick retries naturally.
//   • DEDUP-AWARE — IAssetPredictiveQueue.Enqueue already de-dups on
//     (Kind, Bcp47, Name) pending rows; the pump surfaces both verdicts
//     (Enqueued vs AlreadyQueued) in its row trace honestly.
//   • NO SILENT FALLBACK — failures log WARN and surface in the report's
//     Failed count + per-row Reason; the pump never swallows them.
//   • RESOLUTION WRITE-BACK — deferred. ResolvedAssetId is stamped by
//     factory-completion-side wiring (ALS2-5 territory), not by the pump.
//     The pump is enqueue-only.
//
// Reason-trace namespace: asset.drift.pump.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedLibrary.Intelligence.Assets.V2.Predictive;

namespace AssetIntelligenceService.Services.Drift;

public sealed class DriftApprovalPump : BackgroundService
{
    public const string Ns = "asset.drift.pump";

    /// <summary>Production default polling interval (30 s per ALS2-4 spec).</summary>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<DriftApprovalPump>? _logger;
    private readonly TimeSpan _interval;

    public DriftApprovalPump(
        IServiceScopeFactory scopes,
        ILogger<DriftApprovalPump>? logger = null,
        TimeSpan? interval = null)
    {
        _scopes   = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _logger   = logger;
        _interval = interval ?? DefaultInterval;
    }

    /// <summary>
    /// One pump tick.  Pure (no async I/O) because both the resolver and
    /// the queue expose synchronous APIs.  Test code calls this directly
    /// to avoid spinning the host timer.
    /// </summary>
    public DriftPumpReport PumpOnce()
    {
        using var scope = _scopes.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IDriftApprovalResolver>();
        var queue    = scope.ServiceProvider.GetRequiredService<IAssetPredictiveQueue>();

        var rows = new List<DriftPumpRow>();
        int enqueued = 0, deduped = 0, failed = 0;

        foreach (var p in resolver.ApprovedAndUnresolved())
        {
            try
            {
                var ok = queue.Enqueue(p.Spec);
                if (ok)
                {
                    enqueued++;
                    rows.Add(new DriftPumpRow(
                        p.ProposalId,
                        DriftPumpAction.Enqueued,
                        $"{Ns}: enqueued kind={p.Spec.Kind} bcp47={p.Spec.Bcp47} name={p.Spec.Name ?? ""}"));
                }
                else
                {
                    deduped++;
                    rows.Add(new DriftPumpRow(
                        p.ProposalId,
                        DriftPumpAction.AlreadyQueued,
                        $"{Ns}: already pending in predictive queue (dedup)"));
                }
            }
            catch (Exception ex)
            {
                failed++;
                rows.Add(new DriftPumpRow(
                    p.ProposalId,
                    DriftPumpAction.Failed,
                    $"{Ns}: enqueue failed: {ex.GetType().Name}: {ex.Message}"));
                _logger?.LogWarning(ex,
                    "{Ns}: enqueue failed for proposal {ProposalId}; will retry next tick.",
                    Ns, p.ProposalId);
            }
        }

        return new DriftPumpReport(enqueued, deduped, failed, rows);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // One immediate pump on startup, then settle into the timer.
        SafePumpOnce();

        var ticker = new PeriodicTimer(_interval);
        try
        {
            while (await ticker.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                SafePumpOnce();
            }
        }
        catch (OperationCanceledException) { /* shutdown */ }
    }

    private void SafePumpOnce()
    {
        try
        {
            var report = PumpOnce();
            _logger?.LogDebug(
                "{Ns}: tick enqueued={Enqueued} deduped={Deduped} failed={Failed}",
                Ns, report.Enqueued, report.Deduped, report.Failed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "{Ns}: tick failed; pump retains state for next tick.", Ns);
        }
    }
}

public enum DriftPumpAction { Enqueued, AlreadyQueued, Failed }

public sealed record DriftPumpRow(Guid ProposalId, DriftPumpAction Action, string Reason);

public sealed record DriftPumpReport(int Enqueued, int Deduped, int Failed, IReadOnlyList<DriftPumpRow> Rows);
