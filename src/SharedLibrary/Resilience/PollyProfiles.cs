using System;
using System.Net.Http;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace SharedLibrary.Resilience;

/// <summary>
/// Centrally-defined Polly v8 resilience profiles.  Locked by RELI.5.
/// </summary>
public static class PollyProfiles
{
    /// <summary>
    /// HTTP profile — 3 retries with exponential backoff (200 ms / 400 ms / 800 ms) +
    /// circuit-breaker that trips on 50% failure ratio inside 30 s window.
    /// </summary>
    public static ResiliencePipeline<HttpResponseMessage> Http { get; } =
        new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                Delay = TimeSpan.FromMilliseconds(200),
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .Handle<TimeoutRejectedException>()
                    .HandleResult(r => (int)r.StatusCode is >= 500 or 408 or 429),
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
            {
                FailureRatio = 0.5,
                MinimumThroughput = 10,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = TimeSpan.FromSeconds(15),
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .HandleResult(r => (int)r.StatusCode >= 500),
            })
            .AddTimeout(TimeSpan.FromSeconds(30))
            .Build();

    /// <summary>
    /// Bus profile — 5 retries with exponential backoff before DLQ.
    /// </summary>
    public static ResiliencePipeline Bus { get; } =
        new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 5,
                BackoffType = DelayBackoffType.Exponential,
                Delay = TimeSpan.FromMilliseconds(500),
                MaxDelay = TimeSpan.FromSeconds(15),
            })
            .AddTimeout(TimeSpan.FromMinutes(2))
            .Build();
}
