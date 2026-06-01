using System;

namespace SharedLibrary.Contracts;

/// <summary>
/// WIRE.4 — Schema-version primitives.  Locked by ADR-0008 (Versioned Contracts).
///
/// Every cross-service surface — HTTP request/response and AMQP <c>Envelope&lt;T&gt;</c> — carries the
/// version number of the contract namespace it was authored against.  A receiver MUST reject any
/// payload whose declared version is not in the receiver's <see cref="SupportedVersions"/> set:
///   • HTTP → <c>400 Problem Details</c> with <see cref="HeaderName"/> echoed in the diagnostics.
///   • AMQP → message dead-lettered with header <c>x-rejection-reason: schema-version-mismatch</c>.
///
/// Producers stamp <see cref="HeaderName"/> on every outbound HTTP request.  Receivers honour
/// <see cref="MissingHeaderDefault"/> when the header is absent (legacy clients).
///
/// Bumping the major version: author <c>SharedLibrary/Contracts/{Domain}/V{N+1}/</c>, run
/// the new version in parallel for ≥7 days (capped at 30 days; tracked in
/// <c>docs/adr/0008-versioned-contracts.md</c>), then deprecate the old folder.
/// </summary>
public static class SchemaVersioning
{
    /// <summary>HTTP header name (also AMQP envelope property and basic-property header).</summary>
    public const string HeaderName = "X-Bharat-SchemaVersion";

    /// <summary>AMQP basic-properties header key (kept identical to HTTP for log-grep parity).</summary>
    public const string AmqpHeaderKey = "x-bharat-schema-version";

    /// <summary>
    /// What to assume when an inbound message OR HTTP request omits the header.
    /// Currently <c>1</c> — every contract folder under <c>SharedLibrary/Contracts/</c> is at <c>V1</c>.
    /// Bump in lockstep with the broadest live version.
    /// </summary>
    public const int MissingHeaderDefault = 1;

    /// <summary>Constant for "no version constraint declared" (used by tests/diagnostics only).</summary>
    public const int Unspecified = 0;

    /// <summary>
    /// Best-effort parse of a header string.  Returns <see cref="MissingHeaderDefault"/> on
    /// null / empty / non-numeric input — receiver still validates against its own
    /// <c>SupportedVersions</c> set and rejects on mismatch.
    /// </summary>
    public static int Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return MissingHeaderDefault;
        return int.TryParse(raw, out var v) && v > 0 ? v : MissingHeaderDefault;
    }

    /// <summary>True if <paramref name="declared"/> is one of the receiver's supported versions.</summary>
    public static bool IsSupported(int declared, params int[] supported) =>
        Array.IndexOf(supported, declared) >= 0;
}
