using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NarrativeService.Services.Audience;
using SharedLibrary.HttpClients;
using Xunit;

namespace IntegrationTests.NarrativeService.Audience;

/// <summary>
/// BNOS Phase I §H-4 — verifies the wire shape of NarrativeService →
/// IntelligenceService audience-trace batch POSTs.
/// </summary>
public sealed class HttpAudienceTraceWriterTests
{
    private const string BaseUrl = "http://intelligenceservice:8080";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static (HttpAudienceTraceWriter writer, StubHandler handler) Build(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHandler(responder);
        var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
        var factory = new SingleClientHttpClientFactory(ServiceNames.Intelligence, http);
        return (new HttpAudienceTraceWriter(factory), handler);
    }

    private static AudienceTraceItem Sample(int step) => new(
        NarrativePlanId:    Guid.Parse("11111111-1111-1111-1111-111111111111"),
        JobId:              Guid.Parse("22222222-2222-2222-2222-222222222222"),
        StepIndex:          step,
        CurrentTimeSeconds: step * 60,
        Engagement:         0.5,
        EmotionalResonance: 0.5,
        CognitiveLoad:      0.5,
        Fatigue:            0.5,
        SimulatorName:      "deterministic-audience-v1");

    [Fact]
    public async Task AppendBatchAsync_Empty_List_Is_NoOp_With_Zero_Written()
    {
        var (writer, handler) = Build(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var written = await writer.AppendBatchAsync(Array.Empty<AudienceTraceItem>());
        written.Should().Be(0);
        handler.LastRequest.Should().BeNull();
    }

    [Fact]
    public async Task AppendBatchAsync_Posts_To_Batch_Path_With_JSON_Array()
    {
        var (writer, handler) = Build(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { written = 2 }, options: JsonOpts),
        });

        var n = await writer.AppendBatchAsync(new[] { Sample(0), Sample(1) });

        n.Should().Be(2);
        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be(HttpAudienceTraceWriter.AppendBatchPath);
    }

    [Fact]
    public async Task AppendBatchAsync_Throws_On_NonSuccess_Status()
    {
        var (writer, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("nope"),
        });
        Func<Task> act = () => writer.AppendBatchAsync(new[] { Sample(0) });
        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public void Constructor_Throws_On_Null_Factory()
    {
        Action act = () => new HttpAudienceTraceWriter(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AppendBatchPath_Matches_IntelligenceService_Route()
    {
        // Keep in lockstep with AudienceTracesController [HttpPost("batch")] under
        // [Route("api/intel/audience-traces")].
        HttpAudienceTraceWriter.AppendBatchPath.Should().Be("/api/intel/audience-traces/batch");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public HttpRequestMessage? LastRequest { get; private set; }
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> r) => _responder = r;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            LastRequest = req;
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(_responder(req));
        }
    }

    private sealed class SingleClientHttpClientFactory : IHttpClientFactory
    {
        private readonly string _expected;
        private readonly HttpClient _client;
        public SingleClientHttpClientFactory(string expected, HttpClient c) { _expected = expected; _client = c; }
        public HttpClient CreateClient(string name)
        {
            if (name != _expected)
                throw new InvalidOperationException($"Expected '{_expected}' got '{name}'.");
            return _client;
        }
    }
}
