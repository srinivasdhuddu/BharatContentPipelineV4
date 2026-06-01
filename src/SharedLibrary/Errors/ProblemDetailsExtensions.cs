using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SharedLibrary.Errors;

/// <summary>
/// WIRE.5 — DI + middleware extensions for <see cref="BharatProblemDetails"/>.
///
/// Usage in <c>Program.cs</c>:
///   <code>
///   builder.Services.AddBharatProblemDetails();
///   var app = builder.Build();
///   app.UseBharatExceptionHandler();
///   </code>
///
/// The exception handler maps any uncaught exception to <see cref="BharatProblemDetails"/>
/// stamped with <see cref="BharatErrorCode.Internal"/>.  Domain code that wants a
/// specific code/status throws <see cref="BharatException"/>.
/// </summary>
public static class ProblemDetailsExtensions
{
    public static IServiceCollection AddBharatProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails();
        return services;
    }

    public static IApplicationBuilder UseBharatExceptionHandler(this IApplicationBuilder app) =>
        app.UseExceptionHandler(handler => handler.Run(async ctx =>
        {
            var feature = ctx.Features.Get<IExceptionHandlerFeature>();
            var ex = feature?.Error;
            var logger = ctx.RequestServices.GetService<ILoggerFactory>()
                ?.CreateLogger("SharedLibrary.Errors");

            var (code, status, retryable) = ex switch
            {
                BharatException be   => (be.Code, be.StatusCode, be.Retryable),
                TimeoutException     => (BharatErrorCode.Timeout, StatusCodes.Status504GatewayTimeout, true),
                OperationCanceledException => (BharatErrorCode.Timeout, StatusCodes.Status504GatewayTimeout, true),
                _                    => (BharatErrorCode.Internal, StatusCodes.Status500InternalServerError, false),
            };

            var correlationRaw = ctx.Request.Headers["X-Bharat-CorrelationId"].ToString();
            Guid? correlationId = Guid.TryParse(correlationRaw, out var c) ? c : null;

            var problem = BharatProblemDetails.Create(
                code: code,
                statusCode: status,
                title: ex?.GetType().Name ?? "InternalError",
                detail: ex?.Message,
                retryable: retryable,
                correlationId: correlationId,
                service: ctx.RequestServices
                    .GetService<Microsoft.Extensions.Hosting.IHostEnvironment>()
                    ?.ApplicationName);

            logger?.LogError(ex, "Unhandled error {Code} @ {Path}: {Message}", code, ctx.Request.Path, ex?.Message);

            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/problem+json";
            await ctx.Response.WriteAsJsonAsync(problem);
        }));
}

/// <summary>
/// Domain-throwable exception that maps cleanly onto <see cref="BharatProblemDetails"/>.
/// Use for predictable failures (validation, state errors, upstream failures) — never for bugs.
/// </summary>
public sealed class BharatException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }
    public bool Retryable { get; }

    public BharatException(string code, int statusCode, string message, bool retryable = false, Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
        StatusCode = statusCode;
        Retryable = retryable;
    }
}
