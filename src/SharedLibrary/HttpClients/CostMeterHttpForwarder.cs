// COST.Bridge — HTTP forwarder for producer-side cost events.
// Sister of HangfireExecutionDispatcher (HTTP-as-bus pattern). Producers register a
// MeasuringCostMeter with this forwarder as the emit delegate; every recorded CostEvent
// is POSTed to the Orchestrator's /api/cost/events endpoint, which folds it into the
// existing ICostTrackingService rollup (LanguageJobId-keyed EF aggregate).
//
// Future swap path (COST.Bus): replace this with a RabbitMQ publisher writing to the
// `cost` exchange — same Func<CostMeterRecordedEvent,CT,Task> shape, no producer churn.
using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Cost.V1;

namespace SharedLibrary.HttpClients;

public sealed class CostMeterHttpForwarder
{
    public const string ClientName = "OrchestratorCostBridge";
    public const string Endpoint   = "/api/cost/events";

    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<CostMeterHttpForwarder> _logger;

    public CostMeterHttpForwarder(IHttpClientFactory httpFactory, ILogger<CostMeterHttpForwarder> logger)
    {
        _httpFactory = httpFactory ?? throw new ArgumentNullException(nameof(httpFactory));
        _logger = logger;
    }

    /// <summary>
    /// Plug into <see cref="SharedLibrary.Intelligence.Cost.MeasuringCostMeter"/> as the emit delegate.
    /// Failure to forward MUST NOT break the producer call: log + swallow.
    /// </summary>
    public async Task ForwardAsync(CostMeterRecordedEvent evt, CancellationToken ct)
    {
        try
        {
            var client = _httpFactory.CreateClient(ClientName);
            var resp = await client.PostAsJsonAsync(Endpoint, evt, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "COST.Bridge: Orchestrator rejected cost event {EventId} for Job {JobId}: HTTP {Status}",
                    evt.EventId, evt.JobId, (int)resp.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "COST.Bridge: failed to forward cost event {EventId} for Job {JobId}. Producer flow continues.",
                evt.EventId, evt.JobId);
        }
    }
}
