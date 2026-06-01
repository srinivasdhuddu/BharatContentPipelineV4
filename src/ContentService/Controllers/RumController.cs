using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace ContentService.Controllers;

/// <summary>
/// OBS.8 — Frontend Real-User-Monitoring (RUM) ingest endpoint.
/// The Angular shell posts page-load + API-call timings here; this controller
/// emits them as structured logs (which OTel forwards to Loki) and as
/// <see cref="System.Diagnostics.Metrics.Histogram{T}"/> samples.
/// </summary>
[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/telemetry/rum")]
public sealed class RumController : ControllerBase
{
    private static readonly System.Diagnostics.Metrics.Meter _meter = new("bharat.rum", "1.0.0");
    private static readonly System.Diagnostics.Metrics.Histogram<double> _pageLoad =
        _meter.CreateHistogram<double>("bharat.rum.page_load.duration", "ms", "Browser page-load duration");
    private static readonly System.Diagnostics.Metrics.Histogram<double> _apiCall =
        _meter.CreateHistogram<double>("bharat.rum.api_call.duration", "ms", "Browser-side API call duration");

    private readonly ILogger<RumController> _logger;
    public RumController(ILogger<RumController> logger) => _logger = logger;

    public sealed record RumEvent(
        string Kind,        // "page_load" | "api_call" | "error"
        string Name,        // route or url
        double DurationMs,
        int? Status,
        string? CorrelationId,
        string? UserAgent,
        long ClientTimestamp);

    [HttpPost]
    public IActionResult Ingest([FromBody] RumEvent[] events)
    {
        if (events is null || events.Length == 0) return Ok(new { count = 0 });

        foreach (var e in events)
        {
            switch (e.Kind)
            {
                case "page_load":
                    _pageLoad.Record(e.DurationMs,
                        new KeyValuePair<string, object?>("route", e.Name));
                    break;
                case "api_call":
                    _apiCall.Record(e.DurationMs,
                        new KeyValuePair<string, object?>("endpoint", e.Name),
                        new KeyValuePair<string, object?>("status", e.Status ?? 0));
                    break;
            }

            _logger.LogInformation(
                "rum kind={Kind} name={Name} duration_ms={Duration} status={Status} correlation_id={Correlation}",
                e.Kind, e.Name, e.DurationMs, e.Status, e.CorrelationId);
        }

        return Ok(new { count = events.Length });
    }
}
