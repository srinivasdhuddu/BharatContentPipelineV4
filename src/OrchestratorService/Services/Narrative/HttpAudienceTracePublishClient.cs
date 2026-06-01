using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.HttpClients;
using SharedLibrary.Models;
using SharedLibrary.Narrative.Script;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — HTTP-backed
/// <see cref="IAudienceTracePublishClient"/> talking to the NarrativeService
/// typed HttpClient (registered via
/// <see cref="BharatHttpClientExtensions.AddBharatHttpClients"/>).
///
/// <para>
/// Keep this client and <c>NarrativeService.Controllers.AudienceTracesController</c>
/// in lockstep — body shape, route, envelope.
/// </para>
/// </summary>
public sealed class HttpAudienceTracePublishClient : IAudienceTracePublishClient
{
    /// <summary>Endpoint path mounted by <c>AudienceTracesController</c> in NarrativeService.</summary>
    public const string PublishPath = "/api/audience-traces/publish";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
    };

    private readonly IHttpClientFactory _factory;

    public HttpAudienceTracePublishClient(IHttpClientFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    /// <summary>Mirrors <c>AudienceTracesController.PublishRequest</c>.</summary>
    private sealed record PublishBody(NarrativePlan Plan, Guid NarrativePlanId, Guid JobId);

    /// <summary>Mirrors <c>AudienceTracesController.PublishResponse</c>.</summary>
    private sealed record PublishResponse(int Written);

    public async Task<int> PublishAsync(
        NarrativePlan plan,
        Guid narrativePlanId,
        Guid jobId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (narrativePlanId == Guid.Empty)
            throw new ArgumentException("NarrativePlanId is required.", nameof(narrativePlanId));

        var client = _factory.CreateClient(ServiceNames.Narrative);

        var body = new PublishBody(plan, narrativePlanId, jobId);
        using var resp = await client.PostAsJsonAsync(PublishPath, body, JsonOpts, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new HttpRequestException(
                $"NarrativeService.AudienceTraces.Publish failed: HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}. Body: {raw}");
        }

        var envelope = await resp.Content
            .ReadFromJsonAsync<ApiResponse<PublishResponse>>(JsonOpts, ct)
            .ConfigureAwait(false);

        if (envelope is null)
            throw new InvalidOperationException(
                "NarrativeService.AudienceTraces.Publish returned an empty response body.");
        if (!envelope.Success || envelope.Data is null)
            throw new InvalidOperationException(
                $"NarrativeService.AudienceTraces.Publish returned an unsuccessful envelope: {envelope.Error}");

        return envelope.Data.Written;
    }
}
