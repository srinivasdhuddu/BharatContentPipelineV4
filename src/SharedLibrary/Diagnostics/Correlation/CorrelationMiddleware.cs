using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SharedLibrary.Diagnostics.Correlation;

/// <summary>
/// WIRE.6 — HTTP middleware: extracts <see cref="CorrelationHeaders.CorrelationId"/> from the
/// request (or mints a new GUID if missing), sets it on the ambient <see cref="BharatCorrelationAccessor"/>,
/// echoes it on the response, and pushes a logger scope so every emitted log line carries
/// <c>correlationId</c> + <c>causationId</c> automatically.
///
/// Outbound propagation is the responsibility of <see cref="BharatHttpClients.CorrelationHandler"/>
/// (HTTP) and the AMQP publisher (RabbitMqMessageBus reads the same accessor).
/// </summary>
public sealed class CorrelationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationMiddleware> _logger;

    public CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, BharatCorrelationAccessor accessor)
    {
        var correlationId =
            TryParseGuid(context.Request.Headers[CorrelationHeaders.CorrelationId]) ?? Guid.NewGuid();
        var causationId =
            TryParseGuid(context.Request.Headers[CorrelationHeaders.CausationId]) ?? Guid.Empty;
        var traceParent = context.Request.Headers[CorrelationHeaders.TraceParent].ToString();

        context.Response.Headers[CorrelationHeaders.CorrelationId] = correlationId.ToString();

        using var _scope = accessor.BeginScope(correlationId, causationId, traceParent);
        using var _log = _logger.BeginScope(new System.Collections.Generic.Dictionary<string, object?>
        {
            ["correlationId"] = correlationId,
            ["causationId"]   = causationId,
            ["traceParent"]   = string.IsNullOrEmpty(traceParent) ? null : traceParent,
        });

        await _next(context);
    }

    private static Guid? TryParseGuid(string? raw) =>
        Guid.TryParse(raw, out var g) ? g : null;
}

public static class CorrelationExtensions
{
    public static IServiceCollection AddBharatCorrelation(this IServiceCollection services)
    {
        services.AddSingleton<BharatCorrelationAccessor>();
        services.AddSingleton<IBharatCorrelation>(sp => sp.GetRequiredService<BharatCorrelationAccessor>());
        return services;
    }

    public static IApplicationBuilder UseBharatCorrelation(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationMiddleware>();
}
