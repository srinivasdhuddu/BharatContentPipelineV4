using System;

namespace SharedLibrary.Messaging.Sagas;

/// <summary>
/// Persisted shape of <c>saga.SagaInstances</c>.
/// State JSON is opaque to the coordinator — only the saga itself deserialises it.
/// </summary>
public sealed class SagaInstance
{
    public Guid SagaId { get; set; }
    public string SagaType { get; set; } = string.Empty;
    public Guid CorrelationId { get; set; }
    public string StateJson { get; set; } = "{}";
    public int Version { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool Completed { get; set; }
}
