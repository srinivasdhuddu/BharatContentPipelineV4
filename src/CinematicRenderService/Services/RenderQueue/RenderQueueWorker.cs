// RQ.6 — Render queue worker (BackgroundService).
// Dequeues RenderJobs, dispatches via CompositeRenderJobDispatcher, records outcomes via
// IRenderJobStore + IRenderReadinessGate, and publishes the 3 RQ bus events:
//   • render.job.progress  — every dispatch (success or failure)
//   • render.batch.ready   — first time gate fires (FailedJobs == 0)
//   • render.batch.failed  — first time gate fires with FailedJobs > 0  (operator banner)
//
// Idempotency invariants:
//   • Dispatcher is the only side-effecting call; outcome write is atomic from caller's view.
//   • Gate's exactly-once Fired flag (Interlocked.Exchange in InProcessRenderReadinessGate)
//     means at-least-once delivery / duplicate enqueue cannot double-fire RenderReady.
//   • Bus failures (publish exception) log+swallow — they never trample the in-memory state.
//
// Cold-start scope: single-attempt per job (no retry). Production swap = Hangfire's retry
// queue at RQ.8; the dispatcher's Failed outcome flows through the gate either way.
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Intelligence.Render;
using SharedLibrary.Messaging;
using RqJobStore = SharedLibrary.Intelligence.Render.IRenderJobStore;

namespace CinematicRenderService.Services.RenderQueue;

public sealed class RenderQueueWorker : BackgroundService
{
    public const string Exchange = "render";
    public const string ProgressRoutingKey = "render.job.progress";
    public const string BatchReadyRoutingKey = "render.batch.ready";
    public const string BatchFailedRoutingKey = "render.batch.failed";

    private readonly IRenderWorkerPool _pool;
    private readonly IRenderJobDispatcher _dispatcher;
    private readonly RqJobStore _store;
    private readonly IRenderReadinessGate _gate;
    private readonly IMessageBus _bus;
    private readonly ILogger<RenderQueueWorker> _log;

    public RenderQueueWorker(
        IRenderWorkerPool pool,
        IRenderJobDispatcher dispatcher,
        RqJobStore store,
        IRenderReadinessGate gate,
        IMessageBus bus,
        ILogger<RenderQueueWorker> log)
    {
        _pool = pool;
        _dispatcher = dispatcher;
        _store = store;
        _gate = gate;
        _bus = bus;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("RQ.6: RenderQueueWorker started; awaiting jobs on in-memory channel");

        while (!stoppingToken.IsCancellationRequested)
        {
            SharedLibrary.Contracts.Render.V1.RenderJob? job;
            try
            {
                job = await _pool.DequeueAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            if (job is null) break; // channel closed

            await ProcessOneAsync(job, stoppingToken).ConfigureAwait(false);
        }

        _log.LogInformation("RQ.6: RenderQueueWorker stopping");
    }

    private async Task ProcessOneAsync(SharedLibrary.Contracts.Render.V1.RenderJob job, CancellationToken ct)
    {
        RenderJobOutcome outcome;
        try
        {
            outcome = await _dispatcher.DispatchAsync(job, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Defensive: dispatcher itself throwing (not the engine — engine throws are
            // already trapped inside CompositeRenderJobDispatcher.DispatchAsync) means the
            // dispatcher contract was violated. Synthesise a Failed outcome so the gate
            // still latches and the batch eventually resolves.
            _log.LogError(ex, "RQ.6: dispatcher threw on {Key}", job.Key);
            outcome = new RenderJobOutcome(
                RenderJobId: job.RenderJobId,
                JobId: job.JobId,
                BatchId: job.BatchId,
                Key: job.Key,
                Status: RenderJobStatus.Failed,
                OutputPath: null,
                ErrorReason: "dispatcher: " + ex.GetType().Name,
                AttemptNumber: job.AttemptNumber,
                DurationMs: 0,
                ResolvedAtUtc: DateTime.UtcNow);
        }

        try
        {
            await _store.RecordOutcomeAsync(outcome, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "RQ.6: store.RecordOutcomeAsync failed for {Key}", outcome.Key);
        }

        // Per-scene progress event. Best-effort — bus publish failure does not abandon the batch.
        await PublishProgressAsync(outcome, ct).ConfigureAwait(false);

        // Ask the readiness gate to roll up. Returns non-null exactly once when the batch
        // crosses 100% resolved (Done + Failed counted). Caller publishes the right event.
        RenderReadyEvent? readyEvent = null;
        try
        {
            readyEvent = await _gate.RecordOutcomeAsync(outcome, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "RQ.6: gate.RecordOutcomeAsync failed for {Key}", outcome.Key);
        }

        if (readyEvent is not null)
        {
            await PublishBatchTerminalAsync(readyEvent, outcome, ct).ConfigureAwait(false);
        }
    }

    private async Task PublishProgressAsync(RenderJobOutcome outcome, CancellationToken ct)
    {
        try
        {
            // CompletedJobs / TotalJobs left at 0 — controller stamps the batch totals onto the
            // event from its own state if needed; this event is primarily for live-progress
            // signal and the orchestrator's RQ.7 consumers don't depend on those fields.
            var progress = new RenderJobProgressEvent(
                JobId: outcome.JobId,
                BatchId: outcome.BatchId,
                RenderJobId: outcome.RenderJobId,
                Key: outcome.Key,
                Status: outcome.Status,
                CompletedJobs: 0,
                TotalJobs: 0,
                UpdatedAtUtc: DateTime.UtcNow);

            var env = new Envelope<RenderJobProgressEvent>
            {
                CorrelationId = outcome.JobId,
                CausationId = outcome.RenderJobId,
                Payload = progress
            };
            await _bus.PublishAsync(Exchange, ProgressRoutingKey, env, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "RQ.6: bus publish (progress) failed for {Key}", outcome.Key);
        }
    }

    private async Task PublishBatchTerminalAsync(RenderReadyEvent readyEvent, RenderJobOutcome trigger, CancellationToken ct)
    {
        // Failed batches re-route to render.batch.failed; success path uses render.batch.ready.
        // RQ.7 OrchestratorService.RenderBatchFailedEventHandler latches JobStatus.Failed via
        // JobStatusProjector (any Failed VideoStatus → JobStatus.Failed).
        if (readyEvent.FailedJobs > 0)
        {
            try
            {
                var failed = new RenderBatchFailedEvent(
                    JobId: readyEvent.JobId,
                    BatchId: readyEvent.BatchId,
                    CompletedJobs: readyEvent.SuccessfulJobs,
                    TotalJobs: readyEvent.TotalJobs,
                    DeadLetteredKey: trigger.Key,
                    Reason: trigger.ErrorReason ?? "render batch had failed scenes",
                    FailedAtUtc: DateTime.UtcNow);

                var env = new Envelope<RenderBatchFailedEvent>
                {
                    CorrelationId = readyEvent.JobId,
                    Payload = failed
                };
                await _bus.PublishAsync(Exchange, BatchFailedRoutingKey, env, ct).ConfigureAwait(false);
                _log.LogInformation("RQ.6: published RenderBatchFailedEvent for batch {BatchId}", readyEvent.BatchId);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "RQ.6: bus publish (batch.failed) failed for {BatchId}", readyEvent.BatchId);
            }
            return;
        }

        try
        {
            var env = new Envelope<RenderReadyEvent>
            {
                CorrelationId = readyEvent.JobId,
                Payload = readyEvent
            };
            await _bus.PublishAsync(Exchange, BatchReadyRoutingKey, env, ct).ConfigureAwait(false);
            _log.LogInformation("RQ.6: published RenderReadyEvent for batch {BatchId}", readyEvent.BatchId);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "RQ.6: bus publish (batch.ready) failed for {BatchId}", readyEvent.BatchId);
        }
    }
}
