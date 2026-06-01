namespace YouTubeService.Utilities;

/// <summary>
/// Utility methods for logging and sanitization.
/// </summary>
public static class LogSanitizer
{
    /// <summary>
    /// Sanitizes user-provided strings for safe logging to prevent log forging attacks.
    /// Removes newlines, control characters, and ANSI escape sequences that could
    /// inject fake log entries or manipulate log viewers.
    /// </summary>
    /// <param name="input">User-provided input to sanitize</param>
    /// <param name="defaultValue">Value to return if input is null/empty (default: "unknown")</param>
    /// <returns>Sanitized string safe for logging</returns>
    public static string Sanitize(string? input, string defaultValue = "unknown")
    {
        if (string.IsNullOrEmpty(input))
            return defaultValue;

        var sanitized = new System.Text.StringBuilder(input.Length);

        foreach (var c in input)
        {
            // Only allow printable ASCII characters (excluding control chars)
            // and common Unicode letters/digits
            if (c >= 0x20 && c < 0x7F)
            {
                // Safe printable ASCII
                sanitized.Append(c);
            }
            else if (char.IsLetterOrDigit(c) || char.IsPunctuation(c) || c == ' ')
            {
                // Safe Unicode letters, digits, and punctuation
                sanitized.Append(c);
            }
            // Skip control characters, newlines, tabs, ANSI escapes, etc.
        }

        return sanitized.ToString();
    }

    /// <summary>
    /// Sanitizes with empty string as default for cases where "unknown" is not appropriate.
    /// </summary>
    public static string SanitizeOrEmpty(string? input) => Sanitize(input, string.Empty);
}
