using Polly;
using Polly.Retry;
using Azure;

namespace SharedLibrary.Services;

/// <summary>
/// Provides resilience policies for API calls with exponential backoff and jitter.
/// </summary>
public static class ResiliencePolicies
{
    /// <summary>
    /// Default retry options for Azure services (handles 429 rate limits).
    /// </summary>
    public static RetryStrategyOptions<T> GetAzureRetryOptions<T>(
        int maxRetries = 5,
        TimeSpan? initialDelay = null,
        TimeSpan? maxDelay = null,
        Action<OnRetryArguments<T>>? onRetry = null)
    {
        return new RetryStrategyOptions<T>
        {
            MaxRetryAttempts = maxRetries,
            BackoffType = DelayBackoffType.Exponential,
            Delay = initialDelay ?? TimeSpan.FromSeconds(1),
            MaxDelay = maxDelay ?? TimeSpan.FromSeconds(30),
            UseJitter = true,
            ShouldHandle = new PredicateBuilder<T>()
                .Handle<RequestFailedException>(ex => 
                    ex.Status == 429 || // Too Many Requests
                    ex.Status == 503 || // Service Unavailable
                    ex.Status == 502 || // Bad Gateway
                    ex.Status == 500)   // Internal Server Error
                .Handle<HttpRequestException>()
                .Handle<TimeoutException>(),
            OnRetry = args =>
            {
                onRetry?.Invoke(args);
                return ValueTask.CompletedTask;
            }
        };
    }

    /// <summary>
    /// Default retry options for HTTP calls.
    /// </summary>
    public static RetryStrategyOptions<HttpResponseMessage> GetHttpRetryOptions(
        int maxRetries = 5,
        Action<OnRetryArguments<HttpResponseMessage>>? onRetry = null)
    {
        return new RetryStrategyOptions<HttpResponseMessage>
        {
            MaxRetryAttempts = maxRetries,
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromSeconds(1),
            MaxDelay = TimeSpan.FromSeconds(30),
            UseJitter = true,
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .Handle<TimeoutException>()
                .HandleResult(r => 
                    (int)r.StatusCode == 429 ||
                    (int)r.StatusCode >= 500),
            OnRetry = args =>
            {
                onRetry?.Invoke(args);
                return ValueTask.CompletedTask;
            }
        };
    }

    /// <summary>
    /// Get retry options for voice service (ElevenLabs). // LAW-6-FALLBACK-OK
    /// </summary>
    public static RetryStrategyOptions<T> GetVoiceServiceRetryOptions<T>(
        int maxRetries = 3,
        Action<OnRetryArguments<T>>? onRetry = null)
    {
        return new RetryStrategyOptions<T>
        {
            MaxRetryAttempts = maxRetries,
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromSeconds(2),
            MaxDelay = TimeSpan.FromSeconds(60),
            UseJitter = true,
            ShouldHandle = new PredicateBuilder<T>()
                .Handle<HttpRequestException>()
                .Handle<TimeoutException>(),
            OnRetry = args =>
            {
                onRetry?.Invoke(args);
                return ValueTask.CompletedTask;
            }
        };
    }

    /// <summary>
    /// Get retry options for video generation.
    /// </summary>
    public static RetryStrategyOptions<T> GetVideoServiceRetryOptions<T>(
        int maxRetries = 3,
        Action<OnRetryArguments<T>>? onRetry = null)
    {
        return new RetryStrategyOptions<T>
        {
            MaxRetryAttempts = maxRetries,
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromSeconds(5),
            MaxDelay = TimeSpan.FromMinutes(2),
            UseJitter = true,
            ShouldHandle = new PredicateBuilder<T>()
                .Handle<HttpRequestException>()
                .Handle<TimeoutException>(),
            OnRetry = args =>
            {
                onRetry?.Invoke(args);
                return ValueTask.CompletedTask;
            }
        };
    }
}

/// <summary>
/// Retry context for tracking retry state across calls.
/// </summary>
public class RetryContext
{
    public int AttemptNumber { get; set; }
    public int MaxAttempts { get; set; }
    public TimeSpan TotalDelay { get; set; }
    public List<Exception> Exceptions { get; } = [];
    public DateTime? NextRetryTime { get; set; }
    
    public bool CanRetry => AttemptNumber < MaxAttempts;
    public int RemainingAttempts => MaxAttempts - AttemptNumber;
}

/// <summary>
/// Result wrapper that includes retry information.
/// </summary>
public class RetryResult<T>
{
    public T? Result { get; set; }
    public bool Success { get; set; }
    public int AttemptsMade { get; set; }
    public TimeSpan TotalTime { get; set; }
    public Exception? LastException { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    
    public static RetryResult<T> Succeeded(T result, int attempts, TimeSpan time) => new()
    {
        Result = result,
        Success = true,
        AttemptsMade = attempts,
        TotalTime = time
    };
    
    public static RetryResult<T> Failed(Exception ex, int attempts, TimeSpan time) => new()
    {
        Success = false,
        AttemptsMade = attempts,
        TotalTime = time,
        LastException = ex,
        ErrorCode = ExtractErrorCode(ex),
        ErrorMessage = ex.Message
    };
    
    private static string? ExtractErrorCode(Exception ex)
    {
        if (ex is RequestFailedException rfe)
            return rfe.Status.ToString();
        if (ex is HttpRequestException hre)
            return hre.StatusCode?.ToString();
        return ex.GetType().Name;
    }
}
