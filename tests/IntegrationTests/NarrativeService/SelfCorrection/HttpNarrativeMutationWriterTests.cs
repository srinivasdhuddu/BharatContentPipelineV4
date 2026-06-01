using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Data.Entities;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.HttpClients;
using Xunit;

namespace IntegrationTests.NarrativeService.SelfCorrection;

/// <summary>
/// BNOS Commit 8c — verifies the wire shape of the NarrativeService → IntelligenceService
/// mutation-write call without spinning up the real IntelligenceService process.
/// </summary>
public sealed class HttpNarrativeMutationWriterTests
{
    private const string BaseUrl = "http://intelligenceservice:8080";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static (HttpNarrativeMutationWriter writer, StubHandler handler) BuildWriter(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHandler(responder);
        var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
        var factory = new SingleClientHttpClientFactory(ServiceNames.Intelligence, http);
        return (new HttpNarrativeMutationWriter(factory), handler);
    }

    private static NarrativeMutationAudit Sample() => new(
        NarrativePlanId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
        TriggeringValidatorLabel: "off-prompt",
        Strategy: "inject-conflict-node",
        IterationNumber: 1,
        DiagnosticMessage: "clip below 0.62 at scene-001");

    private static MeasuredArtifactScoreEntity Unused() => new(); // pull-in to keep ref consistent across tests project

    [Fact]
    public async Task AppendAsync_Posts_To_Append_Path_With_JSON_Body()
    {
        var (writer, handler) = BuildWriter(req =>
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = Guid.NewGuid() }, options: JsonOpts),
            };
        });

        await writer.AppendAsync(Sample());

        handler.LastRequest.Should().NotBeNull();
        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be(HttpNarrativeMutationWriter.AppendPath);
        handler.LastRequest.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task AppendAsync_Body_Round_Trips_Audit_Fields()
    {
        string? observed = null;
        var (writer, _) = BuildWriter(req =>
        {
            observed = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = Guid.NewGuid() }, options: JsonOpts),
            };
        });

        await writer.AppendAsync(Sample());

        observed.Should().NotBeNull();
        observed!.Should().Contain("11111111-1111-1111-1111-111111111111");
        observed.Should().Contain("off-prompt");
        observed.Should().Contain("inject-conflict-node");
        observed.Should().Contain("\"iterationNumber\":1");
    }

    [Fact]
    public async Task AppendAsync_Returns_Server_Side_Id()
    {
        var serverId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var (writer, _) = BuildWriter(req =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = serverId }, options: JsonOpts),
            });

        var id = await writer.AppendAsync(Sample());

        id.Should().Be(serverId);
    }

    [Fact]
    public async Task AppendAsync_Throws_On_Non_Success_Status()
    {
        var (writer, _) = BuildWriter(req =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("Strategy is required."),
            });

        Func<Task> act = () => writer.AppendAsync(Sample());

        await act.Should().ThrowAsync<HttpRequestException>()
            .WithMessage("*HTTP 400*");
    }

    [Fact]
    public async Task AppendAsync_Throws_On_Empty_Id_Response()
    {
        var (writer, _) = BuildWriter(req =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = Guid.Empty }, options: JsonOpts),
            });

        Func<Task> act = () => writer.AppendAsync(Sample());

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void Constructor_Throws_On_Null_Factory()
    {
        Action act = () => new HttpNarrativeMutationWriter(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Append_Path_Matches_IntelligenceService_Route()
    {
        // Keep in lockstep with NarrativeMutationsController [HttpPost] under
        // [Route("api/intel/narrative-mutations")].
        HttpNarrativeMutationWriter.AppendPath.Should().Be("/api/intel/narrative-mutations");
    }

    // ───────────────────────────────────────────────────────────────────────
    // Helpers (mirror Commit 7c chokepoint-client tests)
    // ───────────────────────────────────────────────────────────────────────

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public HttpRequestMessage? LastRequest { get; private set; }

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(_responder(request));
        }
    }

    private sealed class SingleClientHttpClientFactory : IHttpClientFactory
    {
        private readonly string _expectedName;
        private readonly HttpClient _client;

        public SingleClientHttpClientFactory(string expectedName, HttpClient client)
        {
            _expectedName = expectedName;
            _client = client;
        }

        public HttpClient CreateClient(string name)
        {
            if (name != _expectedName)
                throw new InvalidOperationException(
                    $"Expected named client '{_expectedName}' but got '{name}'.");
            return _client;
        }
    }
}
