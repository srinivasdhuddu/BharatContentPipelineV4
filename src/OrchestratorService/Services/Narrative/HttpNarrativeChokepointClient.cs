using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.HttpClients;
using SharedLibrary.Models;
using SharedLibrary.Narrative.Conducting;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// HTTP-backed <see cref="INarrativeChokepointClient"/> talking to the
/// <c>NarrativeService</c> typed HttpClient (registered via
/// <see cref="BharatHttpClientExtensions.AddBharatHttpClients"/>).
/// </summary>
public sealed class HttpNarrativeChokepointClient : INarrativeChokepointClient
{
    /// <summary>Endpoint path mounted by <c>ConductorController</c> in NarrativeService.</summary>
    public const string ConductPath = "/api/conductor/conduct";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
    };

    private readonly IHttpClientFactory _factory;

    public HttpNarrativeChokepointClient(IHttpClientFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task<ExperiencePlan> ConductAsync(ConductionRequest request, CancellationToken ct = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        if (request.Plan is null) throw new ArgumentException("Plan is required.", nameof(request));

        var client = _factory.CreateClient(ServiceNames.Narrative);

        using var resp = await client.PostAsJsonAsync(ConductPath, request, JsonOpts, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new HttpRequestException(
                $"NarrativeService.Conduct failed: HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}. Body: {body}");
        }

        var envelope = await resp.Content
            .ReadFromJsonAsync<ApiResponse<ExperiencePlan>>(JsonOpts, ct)
            .ConfigureAwait(false);

        if (envelope is null)
            throw new InvalidOperationException("NarrativeService.Conduct returned an empty response body.");
        if (!envelope.Success || envelope.Data is null)
            throw new InvalidOperationException(
                $"NarrativeService.Conduct returned an unsuccessful envelope: {envelope.Error}");

        return envelope.Data;
    }
}
