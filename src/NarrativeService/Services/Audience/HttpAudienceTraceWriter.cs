using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.HttpClients;

namespace NarrativeService.Services.Audience;

/// <summary>
/// BNOS Phase I §H-4 — HTTP-backed <see cref="IAudienceTraceWriter"/>
/// talking to IntelligenceService via the named typed HttpClient
/// <see cref="ServiceNames.Intelligence"/>.
///
/// <para>
/// Endpoint shape mirrors <c>AudienceTracesController.AppendRequest</c>
/// (the existing single-writer surface from C14). Keep this client and
/// that controller in lockstep.
/// </para>
/// </summary>
public sealed class HttpAudienceTraceWriter : IAudienceTraceWriter
{
    /// <summary>Endpoint path mounted by <c>AudienceTracesController</c>.</summary>
    public const string AppendBatchPath = "/api/intel/audience-traces/batch";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IHttpClientFactory _factory;

    public HttpAudienceTraceWriter(IHttpClientFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    private sealed record AppendBody(
        Guid   NarrativePlanId,
        Guid   JobId,
        int    StepIndex,
        int    CurrentTimeSeconds,
        double Engagement,
        double EmotionalResonance,
        double CognitiveLoad,
        double Fatigue,
        string? SimulatorName);

    private sealed record AppendBatchResponse(int Written);

    public async Task<int> AppendBatchAsync(IReadOnlyList<AudienceTraceItem> items, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0) return 0;

        var client = _factory.CreateClient(ServiceNames.Intelligence);

        var body = new AppendBody[items.Count];
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            body[i] = new AppendBody(
                it.NarrativePlanId, it.JobId, it.StepIndex, it.CurrentTimeSeconds,
                it.Engagement, it.EmotionalResonance, it.CognitiveLoad, it.Fatigue,
                it.SimulatorName);
        }

        using var resp = await client.PostAsJsonAsync(AppendBatchPath, body, JsonOpts, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new HttpRequestException(
                $"IntelligenceService.AudienceTraces.AppendBatch failed: HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}. Body: {raw}");
        }

        var dto = await resp.Content
            .ReadFromJsonAsync<AppendBatchResponse>(JsonOpts, ct)
            .ConfigureAwait(false);

        return dto?.Written ?? items.Count;
    }
}
