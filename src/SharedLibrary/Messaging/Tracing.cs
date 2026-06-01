using System.Diagnostics;
using OpenTelemetry.Context.Propagation;

namespace SharedLibrary.Messaging;

/// <summary>
/// OBS.3 — RabbitMQ tracing helpers.  W3C trace-context flows across the bus
/// via the <see cref="Envelope{T}.TraceParent"/> field plus AMQP <c>x-trace-parent</c>
/// header, so a publish→consume hop appears as one continuous span tree in
/// Tempo/Jaeger.
///
/// Span naming convention (locked):
///   • <c>bus.publish/{exchange}.{routingKey}</c>  on the producer side
///   • <c>bus.consume/{exchange}.{routingKey}</c>  on the consumer side
/// </summary>
public static class BusTracing
{
    private static readonly TextMapPropagator _propagator = Propagators.DefaultTextMapPropagator;
    public static readonly System.Diagnostics.ActivitySource Source = Diagnostics.BharatTelemetry.Bus;

    /// <summary>
    /// Start a producer span, inject the W3C traceparent into the supplied
    /// envelope, and return the activity (caller disposes when done).
    /// </summary>
    public static Activity? StartPublish<T>(string exchange, string routingKey, Envelope<T> envelope)
        where T : class
    {
        var name = $"bus.publish/{exchange}.{routingKey}";
        var act = Source.StartActivity(name, ActivityKind.Producer);
        if (act is not null)
        {
            act.SetTag("messaging.system", "rabbitmq");
            act.SetTag("messaging.destination", exchange);
            act.SetTag("messaging.rabbitmq.routing_key", routingKey);
            act.SetTag("messaging.message_id", envelope.MessageId.ToString());
            act.SetTag("messaging.correlation_id", envelope.CorrelationId.ToString());
            act.SetTag("messaging.message_payload_type", envelope.MessageType);
        }

        // Inject the *current* activity's context (may be the one we just started,
        // or a parent span if Source isn't enabled but a parent activity exists).
        var current = Activity.Current;
        if (current is not null)
        {
            // The TraceParent on the envelope is init-only; we set the header dict
            // and let the bus copy it onto the AMQP properties.
            envelope.Headers["traceparent"] = $"00-{current.TraceId}-{current.SpanId}-{(current.ActivityTraceFlags.HasFlag(ActivityTraceFlags.Recorded) ? "01" : "00")}";
            if (!string.IsNullOrEmpty(current.TraceStateString))
            {
                envelope.Headers["tracestate"] = current.TraceStateString;
            }
        }
        return act;
    }

    /// <summary>
    /// Start a consumer span by extracting the W3C traceparent the producer
    /// stamped on the envelope, so producer + consumer end up under one trace.
    /// </summary>
    public static Activity? StartConsume<T>(string exchange, string routingKey, Envelope<T> envelope)
        where T : class
    {
        var name = $"bus.consume/{exchange}.{routingKey}";
        ActivityContext parentCtx = default;

        if (envelope.Headers.TryGetValue("traceparent", out var tp) && !string.IsNullOrWhiteSpace(tp))
        {
            // Format: 00-<traceid>-<parentid>-<flags>
            try
            {
                var parts = tp.Split('-');
                if (parts.Length == 4 && parts[0] == "00")
                {
                    var traceId = ActivityTraceId.CreateFromString(parts[1]);
                    var spanId  = ActivitySpanId.CreateFromString(parts[2]);
                    var flags   = parts[3] == "01" ? ActivityTraceFlags.Recorded : ActivityTraceFlags.None;
                    var ts      = envelope.Headers.TryGetValue("tracestate", out var t) ? t : null;
                    parentCtx = new ActivityContext(traceId, spanId, flags, ts, isRemote: true);
                }
            }
            catch { /* malformed traceparent → start a new root */ }
        }

        var act = Source.StartActivity(name, ActivityKind.Consumer, parentCtx);
        if (act is not null)
        {
            act.SetTag("messaging.system", "rabbitmq");
            act.SetTag("messaging.destination", exchange);
            act.SetTag("messaging.rabbitmq.routing_key", routingKey);
            act.SetTag("messaging.message_id", envelope.MessageId.ToString());
            act.SetTag("messaging.correlation_id", envelope.CorrelationId.ToString());
            act.SetTag("messaging.message_payload_type", envelope.MessageType);
        }
        return act;
    }
}
