using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting; // TestNarrativePlanBuilder
using OrchestratorService.Services.Narrative;
using SharedLibrary.HttpClients;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — Orchestrator-side adapter for
/// NarrativeService's audience-trace publisher endpoint. Verifies HTTP
/// shape (URL/method/body) and envelope unwrapping without touching a real
/// NarrativeService process.
/// </summary>
public sealed class HttpAudienceTracePublishClientTests
{
    private const string BaseUrl = "http://narrativeservice:8080";

    private static readonly Guid PlanId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private static readonly Guid JobId  = Guid.Parse("88888888-8888-8888-8888-888888888888");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
    };

    private sealed record PublishResponse(int Written);
    private sealed record PublishBodyView(Guid NarrativePlanId, Guid JobId);

    private static (HttpAudienceTracePublishClient client, StubHandler handler) BuildClient(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHandler(responder);
        var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
        var factory = new SingleClientHttpClientFactory(ServiceNames.Narrative, http);
        return (new HttpAudienceTracePublishClient(factory), handler);
    }

    private static HttpResponseMessage OkEnvelope(int written)
    {
        var env = SharedLibrary.Models.ApiResponse<PublishResponse>.Ok(new PublishResponse(written));
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(env, options: JsonOpts),
        };
    }

    [Fact]
    public async Task PublishAsync_Posts_To_Publish_Path_With_JSON_Body()
    {
        var (client, handler) = BuildClient(_ => OkEnvelope(11));

        await client.PublishAsync(TestNarrativePlanBuilder.Linear("oc_plan_001"), PlanId, JobId);

        handler.LastRequest.Should().NotBeNull();
        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be(HttpAudienceTracePublishClient.PublishPath);
        handler.LastRequest.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task PublishAsync_Returns_Written_From_Envelope()
    {
        var (client, _) = BuildClient(_ => OkEnvelope(42));

        var written = await client.PublishAsync(
            TestNarrativePlanBuilder.Linear("oc_plan_002"), PlanId, JobId);

        written.Should().Be(42);
    }

    [Fact]
    public async Task PublishAsync_Sends_PlanId_And_JobId_In_Body()
    {
        var (client, handler) = BuildClient(_ => OkEnvelope(0));

        await client.PublishAsync(TestNarrativePlanBuilder.Linear("oc_plan_003"), PlanId, JobId);

        var raw = await handler.LastRequest!.Content!.ReadAsStringAsync();
        var view = JsonSerializer.Deserialize<PublishBodyView>(raw, JsonOpts);
        view.Should().NotBeNull();
        view!.NarrativePlanId.Should().Be(PlanId);
        view.JobId.Should().Be(JobId);
    }

    [Fact]
    public async Task PublishAsync_Throws_HttpRequestException_On_NonSuccess()
    {
        var (client, _) = BuildClient(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("nope"),
        });

        Func<Task> act = () => client.PublishAsync(
            TestNarrativePlanBuilder.Linear("oc_plan_004"), PlanId, JobId);
        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task PublishAsync_Throws_When_Envelope_Unsuccessful()
    {
        var (client, _) = BuildClient(_ =>
        {
            var env = SharedLibrary.Models.ApiResponse<PublishResponse>.Fail("boom");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(env, options: JsonOpts),
            };
        });

        Func<Task> act = () => client.PublishAsync(
            TestNarrativePlanBuilder.Linear("oc_plan_005"), PlanId, JobId);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task PublishAsync_Throws_On_Empty_PlanId()
    {
        var (client, _) = BuildClient(_ => OkEnvelope(0));
        Func<Task> act = () => client.PublishAsync(
            TestNarrativePlanBuilder.Linear("oc_plan_006"), Guid.Empty, JobId);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void Constructor_Throws_On_Null_Factory()
    {
        Action act = () => new HttpAudienceTracePublishClient(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Publish_Path_Matches_NarrativeService_Route()
    {
        // Keep in lockstep with NarrativeService.Controllers.AudienceTracesController
        // [HttpPost("publish")] under [Route("api/audience-traces")].
        HttpAudienceTracePublishClient.PublishPath.Should().Be("/api/audience-traces/publish");
    }

    // ───────────────────────────────────────────────────────────────────────
    // Helpers (mirror HttpNarrativeChokepointClientTests)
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
