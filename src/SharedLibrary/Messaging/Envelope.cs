using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharedLibrary.Messaging;

/// <summary>
/// Canonical wire envelope for every cross-service message published on the RabbitMQ bus.
/// Locked by ADR-0006. Every field is mandatory (except <see cref="TraceParent"/> which falls
/// back to "00-…").  Schema-version mismatches are routed to the DLQ (see ADR-0008).
/// </summary>
public sealed class Envelope<T> where T : class
{
    /// <summary>Globally unique message id — used for idempotency keying.</summary>
    public Guid MessageId { get; init; } = Guid.NewGuid();

    /// <summary>Correlates every message in the same workflow (job-scoped).</summary>
    public Guid CorrelationId { get; init; }

    /// <summary>The MessageId that *caused* this message.  Empty for root events.</summary>
    public Guid CausationId { get; init; }

    public DateTime OccurredAtUtc { get; init; } = DateTime.UtcNow;

    /// <summary>Schema version for the payload type.  Routed to DLQ on mismatch.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>W3C trace-context.  Empty string is allowed (will be auto-generated).</summary>
    public string TraceParent { get; init; } = string.Empty;

    /// <summary>Logical event/command name e.g. <c>asset.script.locked</c>.</summary>
    public string MessageType { get; init; } = typeof(T).Name;

    /// <summary>Optional bag of headers (e.g. tenant, locale).</summary>
    public Dictionary<string, string> Headers { get; init; } = new();

    public required T Payload { get; init; }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
