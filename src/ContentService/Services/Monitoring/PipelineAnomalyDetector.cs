using Microsoft.Extensions.Logging;
using SharedLibrary.Diagnostics;
using SharedLibrary.Messaging;

namespace ContentService.Services.Monitoring;

/// <summary>
/// OBS.7 — Pipeline anomaly detector.  Listens for stage-duration metrics
/// and publishes a <c>pipeline.anomaly.detected</c> event when an outlier is
/// observed (placeholder z-score gate; ML.N.8 will replace the heuristic with
/// a trained model — see ADR-0005 "ML.NET decision-support only").
/// </summary>
public interface IPipelineAnomalyDetector
{
    /// <summary>Feed a single observation (stage duration in seconds).</summary>
    Task ObserveAsync(string stage, double durationSeconds, Guid jobId, CancellationToken ct = default);
}

public sealed record PipelineAnomalyDetected(
    Guid JobId,
    string Stage,
    double ObservedSeconds,
    double BaselineSeconds,
    double ZScore,
    string DetectedAt);

public sealed class PipelineAnomalyDetector : IPipelineAnomalyDetector
{
    private const string Exchange   = "bharat.events";
    private const string RoutingKey = "pipeline.anomaly.detected";

    // Naive in-memory baseline; replaced by ML.N.8.
    private readonly Dictionary<string, (double mean, double stdDev, int n)> _baseline = new();
    private readonly object _lock = new();

    private readonly IMessageBus _bus;
    private readonly ILogger<PipelineAnomalyDetector> _logger;

    public PipelineAnomalyDetector(IMessageBus bus, ILogger<PipelineAnomalyDetector> logger)
    {
        _bus = bus;
        _logger = logger;
    }

    public async Task ObserveAsync(string stage, double durationSeconds, Guid jobId, CancellationToken ct = default)
    {
        // OBS.4 — record stage duration on the central histogram.
        BharatTelemetry.JobStageDuration.Record(durationSeconds,
            new KeyValuePair<string, object?>("stage", stage));

        double mean, std; int n;
        lock (_lock)
        {
            if (!_baseline.TryGetValue(stage, out var b))
            {
                _baseline[stage] = (durationSeconds, 0d, 1);
                return;
            }
            // Welford online update
            var newN = b.n + 1;
            var delta = durationSeconds - b.mean;
            var newMean = b.mean + delta / newN;
            var newM2 = (b.stdDev * b.stdDev * (b.n - 1)) + delta * (durationSeconds - newMean);
            var newStd = newN > 1 ? Math.Sqrt(newM2 / (newN - 1)) : 0d;
            _baseline[stage] = (newMean, newStd, newN);
            mean = newMean; std = newStd; n = newN;
        }

        if (n < 30 || std <= 0) return; // need a baseline first

        var z = (durationSeconds - mean) / std;
        if (Math.Abs(z) < 3.0) return;   // 3-sigma gate

        _logger.LogWarning("Pipeline anomaly: stage={Stage} duration={Duration:F2}s z={Z:F2} (mean={Mean:F2}, std={Std:F2})",
            stage, durationSeconds, z, mean, std);

        var evt = new PipelineAnomalyDetected(
            JobId: jobId,
            Stage: stage,
            ObservedSeconds: durationSeconds,
            BaselineSeconds: mean,
            ZScore: z,
            DetectedAt: DateTimeOffset.UtcNow.ToString("O"));

        var envelope = new Envelope<PipelineAnomalyDetected>
        {
            CorrelationId = jobId,
            Payload = evt,
            MessageType = RoutingKey,
            SchemaVersion = 1,
        };
        await _bus.PublishAsync(Exchange, RoutingKey, envelope, ct).ConfigureAwait(false);
    }
}
