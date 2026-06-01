using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace SharedLibrary.Messaging;

/// <summary>
/// DI extension that wires RabbitMQ + declares the six locked exchanges + DLX +
/// per-context dead-letter queues.  Idempotent — safe to call on every startup.
/// </summary>
public static class MessageBusExtensions
{
    /// <summary>
    /// Register the canonical bus.  Reads <c>RabbitMq</c> config section into <see cref="BusOptions"/>,
    /// declares all topology, registers <see cref="RabbitMqMessageBus"/> as a singleton.
    /// </summary>
    public static IServiceCollection AddBharatMessageBus(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<BusOptions>? configure = null)
    {
        services.Configure<BusOptions>(configuration.GetSection("RabbitMq"));
        if (configure is not null) services.Configure(configure);

        services.AddSingleton<IMessageBus, RabbitMqMessageBus>();
        services.AddSingleton<TopologyDeclarer>();
        services.AddHostedService<TopologyDeclarerHostedService>();
        return services;
    }

    /// <summary>Register a message handler binding (queue → exchange → routing-key).</summary>
    public static IServiceCollection AddMessageHandler<TPayload, THandler>(
        this IServiceCollection services,
        string exchange,
        string routingKey,
        int schemaVersion = 1)
        where TPayload : class
        where THandler : class, IMessageHandler<TPayload>
    {
        services.AddScoped<THandler>();
        services.AddSingleton(new MessageHandlerRegistration(
            exchange, routingKey, typeof(TPayload), typeof(THandler), schemaVersion));
        return services;
    }
}

/// <summary>
/// Declares the six locked exchanges + DLX + per-context dead-letter queues idempotently.
/// </summary>
internal sealed class TopologyDeclarer
{
    private readonly RabbitMqMessageBus _bus;
    private readonly BusOptions _options;
    private readonly ILogger<TopologyDeclarer> _logger;

    public TopologyDeclarer(IMessageBus bus, Microsoft.Extensions.Options.IOptions<BusOptions> options,
        ILogger<TopologyDeclarer> logger)
    {
        _bus = (RabbitMqMessageBus)bus;
        _options = options.Value;
        _logger = logger;
    }

    public void Declare()
    {
        using var ch = _bus.Connection.CreateModel();

        // Dead-letter exchange (topic) + per-context DLQs
        ch.ExchangeDeclare(_options.DeadLetterExchange, ExchangeType.Topic, durable: true, autoDelete: false);
        foreach (var ex in BusOptions.LockedExchanges)
        {
            // Topic exchange (canonical context)
            ch.ExchangeDeclare(ex, ExchangeType.Topic, durable: true, autoDelete: false);

            // Per-context DLQ
            var dlq = $"{ex}.dlq";
            ch.QueueDeclare(dlq, durable: true, exclusive: false, autoDelete: false, arguments: null);
            ch.QueueBind(dlq, _options.DeadLetterExchange, $"{ex}.#");
            _logger.LogInformation("Declared exchange {Exchange} + DLQ {Dlq}", ex, dlq);
        }
    }
}

internal sealed class TopologyDeclarerHostedService : Microsoft.Extensions.Hosting.IHostedService
{
    private readonly TopologyDeclarer _declarer;
    public TopologyDeclarerHostedService(TopologyDeclarer declarer) => _declarer = declarer;

    public System.Threading.Tasks.Task StartAsync(System.Threading.CancellationToken ct)
    {
        _declarer.Declare();
        return System.Threading.Tasks.Task.CompletedTask;
    }
    public System.Threading.Tasks.Task StopAsync(System.Threading.CancellationToken ct)
        => System.Threading.Tasks.Task.CompletedTask;
}
