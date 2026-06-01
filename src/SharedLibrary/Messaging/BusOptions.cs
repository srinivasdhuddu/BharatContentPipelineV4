using System.Collections.Generic;

namespace SharedLibrary.Messaging;

/// <summary>
/// Options bound from <c>RabbitMq</c> configuration section.  Locked by ADR-0006.
/// </summary>
public sealed class BusOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string VirtualHost { get; set; } = "bharat";
    public string UserName { get; set; } = "bharat-pipeline";
    public string Password { get; set; } = string.Empty;

    /// <summary>Logical service identity used to namespace consumer queues (<c>{service}.{exchange}.q</c>).</summary>
    public string ServiceName { get; set; } = "unknown-service";

    /// <summary>Prefetch count for consumer fairness.</summary>
    public ushort PrefetchCount { get; set; } = 16;

    /// <summary>Enable publisher confirms (recommended on, mandatory in production).</summary>
    public bool PublisherConfirms { get; set; } = true;

    /// <summary>Default schema version stamped on outgoing envelopes.</summary>
    public int DefaultSchemaVersion { get; set; } = 1;

    /// <summary>Connection-recovery interval in seconds.</summary>
    public int RecoveryIntervalSeconds { get; set; } = 10;

    /// <summary>The six locked exchanges from ADR-0006 §2.7 — declared idempotently on startup.</summary>
    public static readonly IReadOnlyList<string> LockedExchanges = new[]
    {
        "asset", "render", "blender", "voice", "videolab", "job"
    };

    /// <summary>Dead-letter exchange name.</summary>
    public string DeadLetterExchange { get; set; } = "dlx";
}
