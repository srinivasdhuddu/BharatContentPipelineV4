using SharedLibrary.Enums;
using SharedLibrary.Models.Database;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Retry strategy interface - handles intelligent retry logic with exponential backoff.
/// </summary>
public interface IRetryStrategy
{
    /// <summary>Calculate the next retry delay based on the current attempt and error type.</summary>
    TimeSpan CalculateNextDelay(int attemptNumber, string? errorCode);
    
    /// <summary>Check if the error is retryable.</summary>
    bool IsRetryable(string? errorCode, string? errorMessage);
    
    /// <summary>Get the maximum number of retry attempts.</summary>
    int MaxAttempts { get; }
    
    /// <summary>Get the maximum delay between retries.</summary>
    TimeSpan MaxDelay { get; }
}

/// <summary>
/// Default exponential backoff retry strategy.
/// </summary>
public class ExponentialBackoffRetryStrategy : IRetryStrategy
{
    private readonly int _maxAttempts;
    private readonly TimeSpan _baseDelay;
    private readonly TimeSpan _maxDelay;
    private readonly HashSet<string> _nonRetryableErrorCodes;

    public int MaxAttempts => _maxAttempts;
    public TimeSpan MaxDelay => _maxDelay;

    public ExponentialBackoffRetryStrategy(
        int maxAttempts = 5,
        int baseDelaySeconds = 30,
        int maxDelaySeconds = 3600) // Max 1 hour
    {
        _maxAttempts = maxAttempts;
        _baseDelay = TimeSpan.FromSeconds(baseDelaySeconds);
        _maxDelay = TimeSpan.FromSeconds(maxDelaySeconds);
        _nonRetryableErrorCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "INVALID_REQUEST",
            "UNAUTHORIZED",
            "FORBIDDEN",
            "NOT_FOUND",
            "CONTENT_POLICY_VIOLATION",
            "INVALID_API_KEY",
            "ACCOUNT_SUSPENDED",
            "QUOTA_EXCEEDED_PERMANENT"
        };
    }

    public TimeSpan CalculateNextDelay(int attemptNumber, string? errorCode)
    {
        // Special handling for rate limits - use longer delays
        var multiplier = errorCode?.Contains("429") == true || 
                        errorCode?.Contains("RATE_LIMIT", StringComparison.OrdinalIgnoreCase) == true
            ? 2.0
            : 1.0;
        
        // Exponential backoff: baseDelay * 2^(attempt-1) with jitter
        var delay = _baseDelay * Math.Pow(2, attemptNumber - 1) * multiplier;
        
        // Add jitter (±20%)
        var jitter = delay * (0.8 + Random.Shared.NextDouble() * 0.4);
        var finalDelay = TimeSpan.FromTicks((long)jitter.Ticks);
        
        return finalDelay > _maxDelay ? _maxDelay : finalDelay;
    }

    public bool IsRetryable(string? errorCode, string? errorMessage)
    {
        if (string.IsNullOrEmpty(errorCode))
            return true; // Assume retryable for unknown errors
        
        // Check for non-retryable error codes
        if (_nonRetryableErrorCodes.Contains(errorCode))
            return false;
        
        // Check error message for non-retryable patterns
        if (!string.IsNullOrEmpty(errorMessage))
        {
            var nonRetryablePatterns = new[]
            {
                "invalid api key",
                "unauthorized",
                "forbidden",
                "account suspended",
                "content policy",
                "invalid request body"
            };
            
            foreach (var pattern in nonRetryablePatterns)
            {
                if (errorMessage.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
        }
        
        return true;
    }
}

/// <summary>
/// Error-aware retry strategy that switches providers on certain errors.
/// </summary>
public class ErrorAwareRetryStrategy : ExponentialBackoffRetryStrategy
{
    private readonly Dictionary<string, string> _fallbackProviders;

    public ErrorAwareRetryStrategy() : base()
    {
        _fallbackProviders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "VOICE_MODEL_UNAVAILABLE", "FallbackVoiceProvider" },
            { "VIDEO_RENDER_FAILED", "FallbackVideoProvider" },
            { "TRANSLATION_QUALITY_LOW", "FallbackTranslationProvider" }
        };
    }

    /// <summary>Get the fallback provider for a specific error code.</summary>
    public string? GetFallbackProvider(string? errorCode)
    {
        if (string.IsNullOrEmpty(errorCode))
            return null;
        
        return _fallbackProviders.TryGetValue(errorCode, out var provider) ? provider : null;
    }
}
