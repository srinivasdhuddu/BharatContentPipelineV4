// Cinema OS A.7 (KAN-13) — LipSync HTTP facade.
//
// Thin client that talks to the Python LipSyncService sidecar (port 5029).
// All payloads are SharedLibrary records — no service-specific DTOs leak
// across the network boundary.

using System.Net.Http.Json;
using SharedLibrary.LipSync;

namespace CinematicRenderService.Services.LipSync;

public sealed class LipSyncClientOptions
{
    public string BaseUrl { get; set; } = "http://lipsyncservice:8080";
    /// <summary>RiggingService URL forwarded to LipSyncService /lipsync/3d.</summary>
    public string RiggingServiceUrl { get; set; } = "http://riggingservice:8080";
    public double DriftThreshMs { get; set; } = 100.0;
}

public interface ILipSyncClient
{
    Task<bool> IsHealthyAsync(CancellationToken ct = default);
    Task<VisemesResponse> GetVisemesAsync(VisemesRequest req, CancellationToken ct = default);
    Task<LipSync2DResponse> Generate2DAsync(LipSync2DRequest req, CancellationToken ct = default);
    Task<LipSync3DResponse> Generate3DAsync(LipSync3DRequest req, CancellationToken ct = default);
    Task<DriftCheckResponse> CheckDriftAsync(DriftCheckRequest req, CancellationToken ct = default);
}

public sealed class HttpLipSyncClient : ILipSyncClient
{
    private readonly HttpClient _http;
    private readonly LipSyncClientOptions _opts;
    private readonly ILogger<HttpLipSyncClient> _log;

    public HttpLipSyncClient(HttpClient http,
        Microsoft.Extensions.Options.IOptions<LipSyncClientOptions> opts,
        ILogger<HttpLipSyncClient> log)
    {
        _http = http;
        _opts = opts.Value;
        _log  = log;
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try
        {
            var r = await _http.GetAsync("/healthz", ct).ConfigureAwait(false);
            return r.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "LipSyncService /healthz unreachable at {Url}", _opts.BaseUrl);
            return false;
        }
    }

    public Task<VisemesResponse> GetVisemesAsync(VisemesRequest req, CancellationToken ct = default)
        => PostAsync<VisemesRequest, VisemesResponse>("/lipsync/visemes", req, ct);

    public Task<LipSync2DResponse> Generate2DAsync(LipSync2DRequest req, CancellationToken ct = default)
        => PostAsync<LipSync2DRequest, LipSync2DResponse>("/lipsync/2d", req, ct);

    public Task<LipSync3DResponse> Generate3DAsync(LipSync3DRequest req, CancellationToken ct = default)
    {
        // Inject the rigging service URL from options if the caller didn't override.
        var withRig = string.IsNullOrWhiteSpace(req.RiggingServiceUrl)
            ? req with { RiggingServiceUrl = _opts.RiggingServiceUrl }
            : req;
        return PostAsync<LipSync3DRequest, LipSync3DResponse>("/lipsync/3d", withRig, ct);
    }

    public Task<DriftCheckResponse> CheckDriftAsync(DriftCheckRequest req, CancellationToken ct = default)
        => PostAsync<DriftCheckRequest, DriftCheckResponse>("/lipsync/drift-check", req, ct);

    private async Task<TResp> PostAsync<TReq, TResp>(string path, TReq body, CancellationToken ct)
    {
        using var resp = await _http.PostAsJsonAsync(path, body, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            // 422 = drift gate failed; surface specifically so callers can react.
            if ((int)resp.StatusCode == 422)
                throw new InvalidOperationException($"LipSync drift gate failed: {text}");
            throw new InvalidOperationException(
                $"LipSyncService {path} returned {(int)resp.StatusCode}: {text}");
        }
        var parsed = await resp.Content.ReadFromJsonAsync<TResp>(cancellationToken: ct).ConfigureAwait(false);
        return parsed ?? throw new InvalidOperationException($"LipSyncService {path} returned empty body.");
    }
}
