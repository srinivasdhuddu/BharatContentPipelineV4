using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;

namespace SharedLibrary.Errors;

/// <summary>
/// WIRE.5 — RFC 7807 Problem Details extended with Bharat-specific diagnostics.
///
/// Every non-2xx HTTP response across the 14 services returns this exact shape.  The base
/// <see cref="ProblemDetails"/> fields (<c>type</c>, <c>title</c>, <c>status</c>, <c>detail</c>,
/// <c>instance</c>) are unchanged from RFC 7807; the additions live as direct properties
/// (serialised via <c>JsonPropertyName</c>) so consumers can deserialise without dipping
/// into <see cref="ProblemDetails.Extensions"/>.
/// </summary>
public sealed class BharatProblemDetails : ProblemDetails
{
    /// <summary>Stable wire code from <see cref="BharatErrorCode"/>.  Required.</summary>
    public string Code { get; set; } = BharatErrorCode.Internal;

    /// <summary>Job-scoped correlation id; populated from the <c>X-Bharat-CorrelationId</c> header.</summary>
    public Guid? CorrelationId { get; set; }

    /// <summary>The MessageId / RequestId that caused this error.  Optional.</summary>
    public Guid? CausationId { get; set; }

    /// <summary>True if a client may retry the same request (idempotently) and reasonably expect success.</summary>
    public bool Retryable { get; set; }

    /// <summary>Suggested retry delay in seconds (informational; clients still apply local backoff).</summary>
    public int? RetryAfterSeconds { get; set; }

    /// <summary>Service that raised the error — e.g. <c>OrchestratorService</c>.</summary>
    public string? Service { get; set; }

    /// <summary>Schema version of the request envelope or contract that produced the error.  Optional.</summary>
    public int? SchemaVersion { get; set; }

    /// <summary>Field-level validation messages keyed by JSON path.  Empty unless code = ValidationFailed.</summary>
    public Dictionary<string, string[]> Errors { get; set; } = new();

    public static BharatProblemDetails Create(
        string code,
        int statusCode,
        string title,
        string? detail = null,
        bool retryable = false,
        int? retryAfterSeconds = null,
        Guid? correlationId = null,
        string? service = null) => new()
    {
        Type   = $"https://docs.bharatcontentpipeline.dev/errors/{code}",
        Title  = title,
        Status = statusCode,
        Detail = detail,
        Code   = code,
        Retryable = retryable,
        RetryAfterSeconds = retryAfterSeconds,
        CorrelationId = correlationId,
        Service = service,
    };
}
