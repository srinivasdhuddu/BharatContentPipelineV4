using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting; // TestNarrativePlanBuilder
using OrchestratorService.Services.Narrative;
using SharedLibrary.HttpClients;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Vm;
using Xunit;
using SharedApiResponse = SharedLibrary.Models.ApiResponse<SharedLibrary.Narrative.Conducting.ExperiencePlan>;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Commit 7c — Orchestrator-side adapter for the ADR-0012 chokepoint.
/// Verifies HTTP shape (URL/method/body) and envelope unwrapping without
/// touching the real NarrativeService process.
/// </summary>
public sealed class HttpNarrativeChokepointClientTests
{
    private const string BaseUrl = "http://narrativeservice:8080";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
    };

    private static ConductionRequest MinimalRequest(string styleProfile = "Hollywood") =>
        new(
            Plan:  TestNarrativePlanBuilder.Linear("plan_7c"),
            Beats: TestNarrativePlanBuilder.SimpleBeats(),
            StyleProfileName: styleProfile);

    private static ExperiencePlan SampleExperiencePlan() =>
        new(
            PlanId: "plan_7c",
            StyleProfileName: "Hollywood",
            ExecutionSlots: Array.Empty<ExecutionSlot>(),
            Shots: Array.Empty<Shot>(),
            ConversationSchedule: null,
            TotalDurationSeconds: 0);

    private static (HttpNarrativeChokepointClient client, StubHandler handler) BuildClient(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHandler(responder);
        var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
        var factory = new SingleClientHttpClientFactory(ServiceNames.Narrative, http);
        return (new HttpNarrativeChokepointClient(factory), handler);
    }

    [Fact]
    public async Task ConductAsync_Posts_To_Conduct_Path_With_JSON_Body()
    {
        var (client, handler) = BuildClient(req =>
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(SharedApiResponse.Ok(SampleExperiencePlan()), options: JsonOpts),
            };
        });

        await client.ConductAsync(MinimalRequest());

        handler.LastRequest.Should().NotBeNull();
        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be(HttpNarrativeChokepointClient.ConductPath);
        handler.LastRequest.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task ConductAsync_Body_Round_Trips_The_ConductionRequest()
    {
        string? observedBody = null;
        var (client, _) = BuildClient(req =>
        {
            observedBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(SharedApiResponse.Ok(SampleExperiencePlan()), options: JsonOpts),
            };
        });

        var sent = MinimalRequest("IndianEpicDrama");
        await client.ConductAsync(sent);

        // Body must be JSON and must carry the style profile + plan id we sent.
        // (Full record round-trip via System.Text.Json depends on positional-record
        // ctor support in NarrativePlan/Beat which is the conductor's concern, not
        // this adapter's — we only assert the wire shape here.)
        observedBody.Should().NotBeNullOrWhiteSpace();
        observedBody.Should().Contain("IndianEpicDrama");
        observedBody.Should().Contain(sent.Plan.Id);
    }

    [Fact]
    public async Task ConductAsync_Returns_Unwrapped_Data_From_ApiResponse_Envelope()
    {
        var experience = SampleExperiencePlan();
        var (client, _) = BuildClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(SharedApiResponse.Ok(experience), options: JsonOpts),
        });

        var result = await client.ConductAsync(MinimalRequest());

        result.Should().NotBeNull();
        result.PlanId.Should().Be(experience.PlanId);
        result.StyleProfileName.Should().Be(experience.StyleProfileName);
    }

    [Fact]
    public async Task ConductAsync_Throws_HttpRequestException_On_Non_Success_Status()
    {
        var (client, _) = BuildClient(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("{\"error\":\"plan required\"}", Encoding.UTF8, "application/json"),
        });

        var act = async () => await client.ConductAsync(MinimalRequest());

        var ex = await act.Should().ThrowAsync<HttpRequestException>();
        ex.Which.Message.Should().Contain("400");
    }

    [Fact]
    public async Task ConductAsync_Throws_When_Envelope_Indicates_Failure()
    {
        var (client, _) = BuildClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(SharedApiResponse.Fail("boom"), options: JsonOpts),
        });

        var act = async () => await client.ConductAsync(MinimalRequest());

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("boom");
    }

    [Fact]
    public async Task ConductAsync_Throws_When_Body_Is_Empty()
    {
        var (client, _) = BuildClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("", Encoding.UTF8, "application/json"),
        });

        var act = async () => await client.ConductAsync(MinimalRequest());

        // Either we surface our own InvalidOperationException (envelope null) or
        // System.Text.Json throws first on empty input — both are acceptable
        // proof that an empty body never silently returns a default ExperiencePlan.
        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task ConductAsync_Throws_ArgumentNullException_For_Null_Request()
    {
        var (client, _) = BuildClient(_ => new HttpResponseMessage(HttpStatusCode.OK));

        var act = async () => await client.ConductAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ConductAsync_Throws_ArgumentException_When_Plan_Missing()
    {
        var (client, _) = BuildClient(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var bad = new ConductionRequest(Plan: null!, Beats: Array.Empty<Beat>(), StyleProfileName: "Hollywood");

        var act = async () => await client.ConductAsync(bad);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ConductAsync_Propagates_Cancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var (client, _) = BuildClient(_ =>
            throw new TaskCanceledException("cancelled"));

        var act = async () => await client.ConductAsync(MinimalRequest(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void Constructor_Throws_On_Null_Factory()
    {
        var act = () => new HttpNarrativeChokepointClient(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Conduct_Path_Matches_NarrativeService_Route()
    {
        // ADR-0012 chokepoint route — keep this in lockstep with
        // NarrativeService.Controllers.ConductorController [HttpPost("conduct")] under
        // [Route("api/conductor")].
        HttpNarrativeChokepointClient.ConductPath.Should().Be("/api/conductor/conduct");
    }

    // ───────────────────────────────────────────────────────────────────────
    // Helpers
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
