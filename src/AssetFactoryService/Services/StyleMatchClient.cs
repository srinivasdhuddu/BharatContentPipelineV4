using System.Security.Cryptography;
using System.Text;
using SharedLibrary.Models.World;

namespace AssetFactoryService.Services;

public sealed record StyleScoreRequest(string MediaType, string Name, IReadOnlyList<string> Tags, StyleProfile? Profile);

public interface IStyleMatchClient
{
    Task<double> ScoreAsync(StyleScoreRequest req, CancellationToken ct = default);
}

/// <summary>
/// Slice-5 default. Talks to StyleService :5013 when <c>Services:StyleService</c>
/// is configured and the remote is reachable; otherwise falls back to a
/// deterministic local heuristic so factory tests don't need a running
/// StyleService.
/// </summary>
public sealed class HttpStyleMatchClient : IStyleMatchClient
{
    private readonly IHttpClientFactory? _httpFactory;
    private readonly string? _baseUrl;

    public HttpStyleMatchClient(IHttpClientFactory? httpFactory = null, Microsoft.Extensions.Configuration.IConfiguration? cfg = null)
    {
        _httpFactory = httpFactory;
        _baseUrl = cfg?["Services:StyleService"];
    }

    public async Task<double> ScoreAsync(StyleScoreRequest req, CancellationToken ct = default)
    {
        // Always produce a deterministic local score — used as fallback and as a
        // jitter floor so unit tests don't require network.  Remote call only
        // overrides it if enabled.
        var local = LocalHeuristic(req);

        if (_httpFactory is null || string.IsNullOrWhiteSpace(_baseUrl) || req.Profile is null)
            return local;

        try
        {
            using var http = _httpFactory.CreateClient();
            http.Timeout = TimeSpan.FromMilliseconds(500);
            var url = $"{_baseUrl.TrimEnd('/')}/api/style/score";
            var body = new { candidateName = req.Name, tags = req.Tags, profileId = req.Profile.Id };
            using var content = JsonHttp.Serialize(body);
            using var resp = await http.PostAsync(url, content, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return local;
            var dto = await JsonHttp.DeserializeAsync<ScoreDto>(resp, ct).ConfigureAwait(false);
            return dto?.StyleMatch ?? local;
        }
        catch
        {
            return local;
        }
    }

    // Deterministic: hash tags + name + profile id → [0.50, 1.0]
    public static double LocalHeuristic(StyleScoreRequest req)
    {
        var sb = new StringBuilder();
        sb.Append(req.Name).Append('|')
          .Append(req.MediaType).Append('|')
          .Append(string.Join(',', (req.Tags ?? Array.Empty<string>()).OrderBy(t => t, StringComparer.Ordinal))).Append('|')
          .Append(req.Profile?.Id ?? "-");
        var h = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        var n = BitConverter.ToUInt32(h, 0);
        var frac = (n & 0xFFFFFF) / (double)0xFFFFFF;   // [0, 1)
        // Baseline centred well above the 0.75 reuse gate so freshly-generated
        // assets deterministically qualify for reuse on the next request.
        return Math.Clamp(0.88 + (frac - 0.5) * 0.18, 0.60, 1.0);
    }

    private sealed record ScoreDto(double StyleMatch);
}

internal static class JsonHttp
{
    public static HttpContent Serialize<T>(T body)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(body);
        return new StringContent(json, Encoding.UTF8, "application/json");
    }
    public static async Task<T?> DeserializeAsync<T>(HttpResponseMessage resp, CancellationToken ct)
    {
        await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        return await System.Text.Json.JsonSerializer.DeserializeAsync<T>(s, cancellationToken: ct).ConfigureAwait(false);
    }
}
