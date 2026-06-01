using System;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace SharedLibrary.Messaging;

/// <summary>
/// Canonical RabbitMQ implementation of <see cref="IMessageBus"/>.
/// Locked by ADR-0006.  No alternative bus is permitted (CI test RELI.4 enforces).
/// </summary>
public sealed class RabbitMqMessageBus : IMessageBus, IDisposable
{
    private readonly BusOptions _options;
    private readonly ILogger<RabbitMqMessageBus> _logger;
    private readonly Lazy<IConnection> _connection;
    private readonly object _channelLock = new();
    private IModel? _publishChannel;

    public RabbitMqMessageBus(IOptions<BusOptions> options, ILogger<RabbitMqMessageBus> logger)
    {
        _options = options.Value;
        _logger = logger;
        _connection = new Lazy<IConnection>(CreateConnection, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    private IConnection CreateConnection()
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            VirtualHost = _options.VirtualHost,
            UserName = _options.UserName,
            Password = _options.Password,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(_options.RecoveryIntervalSeconds),
            DispatchConsumersAsync = true,
            ClientProvidedName = $"{_options.ServiceName}.publisher",
        };
        _logger.LogInformation("RabbitMQ connecting to {Host}:{Port} vhost={Vhost} as {User}",
            _options.HostName, _options.Port, _options.VirtualHost, _options.UserName);
        return factory.CreateConnection();
    }

    public IConnection Connection => _connection.Value;

    private IModel GetOrCreatePublishChannel()
    {
        if (_publishChannel is { IsOpen: true }) return _publishChannel;
        lock (_channelLock)
        {
            if (_publishChannel is { IsOpen: true }) return _publishChannel;
            _publishChannel = _connection.Value.CreateModel();
            if (_options.PublisherConfirms)
            {
                _publishChannel.ConfirmSelect();
            }
            return _publishChannel;
        }
    }

    public Task PublishAsync<T>(
        string exchange,
        string routingKey,
        Envelope<T> envelope,
        CancellationToken ct = default) where T : class
    {
        if (string.IsNullOrWhiteSpace(exchange)) throw new ArgumentException("exchange required", nameof(exchange));
        if (string.IsNullOrWhiteSpace(routingKey)) throw new ArgumentException("routingKey required", nameof(routingKey));
        ArgumentNullException.ThrowIfNull(envelope);

        // OBS.3 — start producer span; injects W3C traceparent into envelope.Headers.
        using var traceActivity = BusTracing.StartPublish(exchange, routingKey, envelope);

        var channel = GetOrCreatePublishChannel();
        var props = channel.CreateBasicProperties();
        props.Persistent = true;
        props.MessageId = envelope.MessageId.ToString();
        props.CorrelationId = envelope.CorrelationId.ToString();
        props.ContentType = "application/json";
        props.Type = envelope.MessageType;
        props.Timestamp = new AmqpTimestamp(((DateTimeOffset)envelope.OccurredAtUtc).ToUnixTimeSeconds());

        var headers = new System.Collections.Generic.Dictionary<string, object>
        {
            ["x-message-id"] = envelope.MessageId.ToString(),
            ["x-correlation-id"] = envelope.CorrelationId.ToString(),
            ["x-causation-id"] = envelope.CausationId.ToString(),
            ["x-schema-version"] = envelope.SchemaVersion,
            ["x-trace-parent"] = envelope.TraceParent ?? string.Empty,
            ["x-publisher"] = _options.ServiceName,
        };
        foreach (var kv in envelope.Headers)
        {
            headers[$"x-h-{kv.Key}"] = kv.Value;
        }
        props.Headers = headers;

        var body = JsonSerializer.SerializeToUtf8Bytes(envelope, Envelope<T>.JsonOptions);
        channel.BasicPublish(exchange: exchange, routingKey: routingKey, mandatory: false,
            basicProperties: props, body: body);

        if (_options.PublisherConfirms)
        {
            channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));
        }
        _logger.LogDebug("Published {Type} → {Exchange}/{Key} msgId={MsgId}",
            envelope.MessageType, exchange, routingKey, envelope.MessageId);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        try { _publishChannel?.Close(); } catch { /* best-effort */ }
        try { if (_connection.IsValueCreated) _connection.Value.Close(); } catch { /* best-effort */ }
    }
}
