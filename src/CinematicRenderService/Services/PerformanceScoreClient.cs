using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace CinematicRenderService.Services;

public sealed record PerformanceSignal(
    Guid AssetId,
    string? Niche,
    string? Language,
    string? Mood,
    double Reward);

public interface IPerformanceScoreClient
{
    /// <summary>
    /// Post a post-render performanceScore tuple to AssetFactory so its ranker
    /// (Slice 5 weights, Slice 8 LinUCB) can learn which assets survived production.
    /// </summary>
    Task SendAsync(PerformanceSignal signal, CancellationToken ct);
}

public sealed class HttpPerformanceScoreClient : IPerformanceScoreClient
{
    private readonly HttpClient _http;
    private readonly IConfiguration _cfg;
    private readonly ILogger<HttpPerformanceScoreClient> _log;

    public HttpPerformanceScoreClient(
        HttpClient http,
        IConfiguration cfg,
        ILogger<HttpPerformanceScoreClient> log)
    {
        _http = http;
        _cfg = cfg;
        _log = log;
    }

    public async Task SendAsync(PerformanceSignal signal, CancellationToken ct)
    {
        var baseUrl = _cfg.GetValue("Services:AssetFactory", "http://assetfactoryservice:8080")!;
        var url = $"{baseUrl.TrimEnd('/')}/api/factory/feedback";
        try
        {
            using var resp = await _http.PostAsJsonAsync(url, signal, ct);
            if (!resp.IsSuccessStatusCode)
                _log.LogWarning("AssetFactory feedback returned {Status} for asset {Asset}",
                    resp.StatusCode, signal.AssetId);
        }
        catch (Exception ex)
        {
            // Feedback is best-effort — never fail a render because the ranker sink is down.
            _log.LogWarning(ex, "AssetFactory feedback call failed for asset {Asset}", signal.AssetId);
        }
    }
}

/// <summary>No-op sink used for unit tests that should not reach out to the ranker.</summary>
public sealed class NullPerformanceScoreClient : IPerformanceScoreClient
{
    public Task SendAsync(PerformanceSignal signal, CancellationToken ct) => Task.CompletedTask;
}
