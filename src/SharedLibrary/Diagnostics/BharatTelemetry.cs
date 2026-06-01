using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace SharedLibrary.Diagnostics;

/// <summary>
/// OBS.3 / OBS.4 — Centralised <see cref="ActivitySource"/> and <see cref="Meter"/>
/// registry for the entire pipeline.  Every service that wants to emit a span
/// or a metric MUST go through these names so the OTel collector picks them up
/// (see <c>AddBharatTelemetry</c>).
///
/// Naming convention (locked):
///   • Activity sources  →  <c>bharat.{domain}</c>   e.g. <c>bharat.bus</c>
///   • Meters            →  <c>bharat.{domain}</c>   e.g. <c>bharat.pipeline</c>
///   • Span names        →  <c>{domain}.{verb}/{detail}</c> e.g. <c>bus.publish/jobs.created</c>
///   • Metric names      →  <c>bharat.{noun}.{unit?}</c>   e.g. <c>bharat.job.stage.duration</c>
/// </summary>
public static class BharatTelemetry
{
    public const string ServiceNamespace = "bharat";

    // ── ActivitySources ──────────────────────────────────────────────────────
    public static readonly ActivitySource Bus       = new("bharat.bus", "1.0.0");
    public static readonly ActivitySource Pipeline  = new("bharat.pipeline", "1.0.0");
    public static readonly ActivitySource Render    = new("bharat.render", "1.0.0");
    public static readonly ActivitySource Asset     = new("bharat.asset", "1.0.0");

    /// <summary>Convenience tuple of every source — fed to <c>AddSource(...)</c>.</summary>
    public static readonly string[] AllActivitySources =
    [
        Bus.Name, Pipeline.Name, Render.Name, Asset.Name
    ];

    // ── Meters & instruments (OBS.4) ─────────────────────────────────────────
    public static readonly Meter PipelineMeter = new("bharat.pipeline", "1.0.0");

    /// <summary>Histogram — wall-clock duration of each pipeline stage in seconds.</summary>
    public static readonly Histogram<double> JobStageDuration =
        PipelineMeter.CreateHistogram<double>(
            name: "bharat.job.stage.duration",
            unit: "s",
            description: "Wall-clock duration of a pipeline stage");

    /// <summary>Histogram — USD cost of a single asset-generation call.</summary>
    public static readonly Histogram<double> AssetGenCostUsd =
        PipelineMeter.CreateHistogram<double>(
            name: "bharat.asset.gen.cost.usd",
            unit: "USD",
            description: "Cost in USD of one external asset generation call");

    /// <summary>Counter — number of renders dispatched per render mode (TS / Iconic / Cinematic / Animated).</summary>
    public static readonly Counter<long> RenderModeCount =
        PipelineMeter.CreateCounter<long>(
            name: "bharat.render.mode.count",
            unit: "{renders}",
            description: "Renders dispatched, tagged by mode={ts|iconic|cinematic|animated}");

    /// <summary>Observable gauge — current depth of a RabbitMQ queue (sampled by host).</summary>
    public static readonly ObservableGauge<long> QueueDepth =
        PipelineMeter.CreateObservableGauge<long>(
            name: "bharat.queue.depth",
            observeValue: () => 0L,           // services replace this via own probe
            unit: "{messages}",
            description: "Current depth of a RabbitMQ queue, tagged by queue={name}");

    public static readonly string[] AllMeters = [PipelineMeter.Name];

    /// <summary>
    /// Every meter the OTel collector should subscribe to. Extended set —
    /// includes domain meters declared in feature modules (e.g. C17 Multiverse).
    /// </summary>
    public static readonly string[] AllMetersExtended =
    [
        PipelineMeter.Name,
        SharedLibrary.Narrative.Multiverse.MultiverseTelemetry.MeterName,
    ];
}
