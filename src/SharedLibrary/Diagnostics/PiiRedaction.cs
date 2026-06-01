using System.Text.RegularExpressions;

namespace SharedLibrary.Diagnostics;

/// <summary>
/// SEC.4 — Defensive PII / credential redaction.  Pass any free-form string
/// through <see cref="Redact"/> before it hits a log sink.  Catches the most
/// common leakage paths: bearer tokens, API keys, JWTs, email addresses,
/// service-account JSON blobs.
///
/// Wire into Serilog via:
/// <code>
/// .Enrich.With&lt;PiiRedactionEnricher&gt;()
/// </code>
/// or call <see cref="Redact"/> directly when log fields contain user input.
/// </summary>
public static class PiiRedaction
{
    private static readonly (Regex Pattern, string Replacement)[] Rules =
    [
        // Authorization: Bearer <token>
        (new Regex(@"(Bearer\s+)[A-Za-z0-9_\-\.]{16,}", RegexOptions.IgnoreCase | RegexOptions.Compiled),
            "$1[REDACTED]"),
        // Standalone JWT
        (new Regex(@"\beyJ[A-Za-z0-9_\-]{10,}\.eyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}\b", RegexOptions.Compiled),
            "[REDACTED-JWT]"),
        // sk-ant-… / sk-…  api keys
        (new Regex(@"\bsk-(ant-)?[A-Za-z0-9_\-]{16,}\b", RegexOptions.Compiled),
            "[REDACTED-APIKEY]"),
        // Google / AWS-style keys
        (new Regex(@"\bAIza[0-9A-Za-z\-_]{35}\b", RegexOptions.Compiled), "[REDACTED-APIKEY]"),
        (new Regex(@"\bAKIA[0-9A-Z]{16}\b",       RegexOptions.Compiled), "[REDACTED-APIKEY]"),
        // private key blocks
        (new Regex(@"-----BEGIN [A-Z ]+PRIVATE KEY-----[\s\S]*?-----END [A-Z ]+PRIVATE KEY-----", RegexOptions.Compiled),
            "[REDACTED-PRIVATE-KEY]"),
        // Email — partial mask (preserve domain)
        (new Regex(@"\b([A-Za-z0-9._%+-]{1,2})[A-Za-z0-9._%+-]*(@[A-Za-z0-9.-]+\.[A-Za-z]{2,})\b", RegexOptions.Compiled),
            "$1***$2"),
    ];

    public static string Redact(string? input)
    {
        if (string.IsNullOrEmpty(input)) return input ?? string.Empty;
        var output = input;
        foreach (var (pattern, repl) in Rules)
        {
            output = pattern.Replace(output, repl);
        }
        return output;
    }
}
