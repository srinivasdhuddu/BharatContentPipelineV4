using System;
using System.Threading;

namespace SharedLibrary.Diagnostics.Correlation;

/// <summary>
/// WIRE.6 — ambient correlation-id accessor.  Populated by middleware on the way in,
/// flushed automatically on the way out, propagated to outbound HTTP + AMQP calls
/// by interceptors that read this same accessor.
/// </summary>
public interface IBharatCorrelation
{
    /// <summary>Job-scoped correlation id.  May be <see cref="Guid.Empty"/> if not yet assigned.</summary>
    Guid CorrelationId { get; }

    /// <summary>The MessageId / RequestId of the inbound trigger that caused the current activity.</summary>
    Guid CausationId { get; }

    /// <summary>W3C trace-context header.  Preserved for OBS milestone.</summary>
    string TraceParent { get; }
}

/// <summary>Mutable accessor — middleware sets values once per request.</summary>
public sealed class BharatCorrelationAccessor : IBharatCorrelation
{
    private static readonly AsyncLocal<CorrelationState> _state = new();

    public Guid CorrelationId => _state.Value?.CorrelationId ?? Guid.Empty;
    public Guid CausationId => _state.Value?.CausationId ?? Guid.Empty;
    public string TraceParent => _state.Value?.TraceParent ?? string.Empty;

    public IDisposable BeginScope(Guid correlationId, Guid causationId, string traceParent)
    {
        var prior = _state.Value;
        _state.Value = new CorrelationState(correlationId, causationId, traceParent);
        return new Scope(() => _state.Value = prior);
    }

    private sealed record CorrelationState(Guid CorrelationId, Guid CausationId, string TraceParent);

    private sealed class Scope : IDisposable
    {
        private readonly Action _onDispose;
        public Scope(Action onDispose) => _onDispose = onDispose;
        public void Dispose() => _onDispose();
    }
}

/// <summary>Header constants — also re-used for AMQP basic-properties.</summary>
public static class CorrelationHeaders
{
    public const string CorrelationId = "X-Bharat-CorrelationId";
    public const string CausationId   = "X-Bharat-CausationId";
    public const string TraceParent   = "traceparent";

    public const string AmqpCorrelationId = "x-bharat-correlation-id";
    public const string AmqpCausationId   = "x-bharat-causation-id";
    public const string AmqpTraceParent   = "x-trace-parent";
}
