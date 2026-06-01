// VL.cog.feedback — Phase H: priors refresher hosted service.
//
// Closes the cognitive plane's learning loop at runtime. Every 60s:
//
//   1. Open a fresh DI scope (BackgroundService is a singleton; PipelineDbContext is scoped).
//   2. Call IJobOutcomeStore.RefreshCacheAsync(lookback=30d, asOfUtc=now).
//   3. The store re-projects priors from JobOutcomes and atomically swaps
//      them into JobOutcomePriorsCache.
//
// CognitivePlanController reads from JobOutcomePriorsCache on every plan
// request — so the latest priors flow into JobCognitiveOrchestrator's
// optional Priors hook (Phase F integration point).
//
// Locked properties:
//   • COLD-START SAFE — until the first refresh completes the cache holds
//     the neutral prior (TotalSampleCount=0). The orchestrator's Phase F
//     contract treats this as "no learning", giving the byte-identical
//     pre-Phase-H behaviour.
//   • LOOKBACK CONSTANT — 30 days. RenderOutcomeJournal.Project applies
//     the same window when re-projecting; consistency matters.
//   • REFRESH INTERVAL — 60 seconds. Tunable via PipelineOrchestrator:
//     PriorsRefreshSeconds config; default 60. Tests override to 0 for
//     immediate refresh.
//   • FAILURE TOLERANT — refresh exceptions are logged at Warning, never
//     crash the host. The cache simply holds its previous value.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Services;

public sealed class JobOutcomePriorsRefresher : BackgroundService
{
    /// <summary>30-day rolling window matches RenderOutcomeJournal's recommended lookback.</summary>
    public static readonly TimeSpan DefaultLookback = TimeSpan.FromDays(30);

    /// <summary>Polling interval; production default = 60s.</summary>
    public static readonly TimeSpan DefaultRefreshInterval = TimeSpan.FromSeconds(60);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<JobOutcomePriorsRefresher> _logger;
    private readonly TimeSpan _lookback;
    private readonly TimeSpan _interval;

    public JobOutcomePriorsRefresher(
        IServiceScopeFactory scopes,
        ILogger<JobOutcomePriorsRefresher> logger,
        TimeSpan? lookback = null,
        TimeSpan? interval = null)
    {
        _scopes   = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _logger   = logger ?? throw new ArgumentNullException(nameof(logger));
        _lookback = lookback ?? DefaultLookback;
        _interval = interval ?? DefaultRefreshInterval;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Run one refresh on startup (rapid feedback for ops); then settle into the timer.
        await SafeRefreshAsync(stoppingToken).ConfigureAwait(false);

        var ticker = new PeriodicTimer(_interval);
        try
        {
            while (await ticker.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await SafeRefreshAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { /* shutdown */ }
    }

    private async Task SafeRefreshAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IJobOutcomeStore>();
            await store.RefreshCacheAsync(_lookback, DateTimeOffset.UtcNow, ct).ConfigureAwait(false);
            _logger.LogDebug(
                "Phase H: priors cache refreshed (lookback={Lookback}, samples={Count})",
                _lookback, store.GetCachedPriors().TotalSampleCount);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex,
                "Phase H: priors refresh failed; cache retains previous value");
        }
    }
}
