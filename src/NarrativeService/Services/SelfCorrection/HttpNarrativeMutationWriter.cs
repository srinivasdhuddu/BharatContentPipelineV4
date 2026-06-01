using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.HttpClients;

namespace NarrativeService.Services.SelfCorrection;

/// <summary>
/// HTTP-backed <see cref="INarrativeMutationWriter"/> talking to
/// <c>IntelligenceService</c> via the named typed HttpClient
/// <see cref="ServiceNames.Intelligence"/>.
/// </summary>
/// <remarks>
/// Endpoint shape mirrors <c>NarrativeMutationsController.AppendRequest</c>.
/// Keep this client and that controller in lockstep.
/// </remarks>
public sealed class HttpNarrativeMutationWriter : INarrativeMutationWriter
{
    /// <summary>Endpoint path mounted by <c>NarrativeMutationsController</c>.</summary>
    public const string AppendPath = "/api/intel/narrative-mutations";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IHttpClientFactory _factory;

    public HttpNarrativeMutationWriter(IHttpClientFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    private sealed record AppendBody(
        Guid NarrativePlanId,
        string TriggeringValidatorLabel,
        string Strategy,
        int IterationNumber,
        string? DiagnosticMessage);

    private sealed record AppendResponse(Guid Id);

    public async Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(audit);

        var client = _factory.CreateClient(ServiceNames.Intelligence);

        var body = new AppendBody(
            audit.NarrativePlanId,
            audit.TriggeringValidatorLabel,
            audit.Strategy,
            audit.IterationNumber,
            audit.DiagnosticMessage);

        using var resp = await client.PostAsJsonAsync(AppendPath, body, JsonOpts, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new HttpRequestException(
                $"IntelligenceService.NarrativeMutations.Append failed: HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}. Body: {raw}");
        }

        var dto = await resp.Content
            .ReadFromJsonAsync<AppendResponse>(JsonOpts, ct)
            .ConfigureAwait(false);

        if (dto is null || dto.Id == Guid.Empty)
            throw new InvalidOperationException(
                "IntelligenceService.NarrativeMutations.Append returned an empty / id-less response body.");

        return dto.Id;
    }
}
