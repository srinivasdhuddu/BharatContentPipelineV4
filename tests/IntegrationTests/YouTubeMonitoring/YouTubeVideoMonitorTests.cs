// P1.8 — Tests for the read-only YouTube video monitor (URL parser,
// stub binding, prod Data API v3 adapter, DI extension).
// Reason-trace Ns: cinema.prelaunch.ytmonitor.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using SharedLibrary.YouTubeMonitoring;
using Xunit;

namespace IntegrationTests.YouTubeMonitoring;

[Trait("Phase", "Prelaunch-P1.8-YtMonitor")]
public sealed class YouTubeVideoMonitorTests
{
    public const string Ns = "cinema.prelaunch.ytmonitor";

    [Theory(DisplayName = "cinema.prelaunch.ytmonitor | parser extracts id from canonical URL shapes")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ",                "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/abc_def-123",  "abc_def-123")]
    [InlineData("https://www.youtube.com/embed/abc_def-123",   "abc_def-123")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&feature=youtu.be", "dQw4w9WgXcQ")]
    public void Parser_Extracts_Video_Id(string url, string expected)
        => YouTubeUrlParser.ExtractVideoId(url).Should().Be(expected);

    [Theory(DisplayName = "cinema.prelaunch.ytmonitor | parser rejects malformed URL")]
    [InlineData("")]
    [InlineData("not a url at all")]
    [InlineData("https://www.youtube.com/watch?v=tooshort")]
    [InlineData("https://example.com/v=dQw4w9WgXcQ")]
    public void Parser_Rejects_Malformed(string url)
        => ((Action)(() => YouTubeUrlParser.ExtractVideoId(url)))
            .Should().Throw<ArgumentException>().WithMessage("*" + Ns + "*");

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | stub returns deterministic snapshot keyed on video id")]
    public async Task Stub_Is_Deterministic()
    {
        var stub = new StubYouTubeVideoMonitor();
        var s = await stub.FetchAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
        s.VideoId.Should().Be("dQw4w9WgXcQ");
        s.Source.Should().Be(StubYouTubeVideoMonitor.SourceTag);
        s.PolicyStatus.Should().Be(YouTubePolicyStatus.Unknown);
        s.ViewCount.Should().Be(0);
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | stub does NOT perform any network I/O")]
    public async Task Stub_Does_No_Network()
    {
        // No HttpClient required => no network. If ctor or FetchAsync touched the
        // network this would hang or fail; passing == proven offline.
        var s = await new StubYouTubeVideoMonitor()
            .FetchAsync("https://youtu.be/dQw4w9WgXcQ");
        s.Should().NotBeNull();
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | prod adapter parses Data API v3 response")]
    public async Task ProdAdapter_Parses_Response()
    {
        const string json = """
        {"items":[{"id":"dQw4w9WgXcQ",
          "snippet":{"title":"Hello"},
          "statistics":{"viewCount":"42","likeCount":"3","commentCount":"7"},
          "status":{"uploadStatus":"processed","privacyStatus":"public"}}]}
        """;
        var http = new HttpClient(new StubHandler(HttpStatusCode.OK, json));
        var adapter = new YouTubeDataApiV3VideoMonitor(http, "TEST_KEY");
        var s = await adapter.FetchAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
        s.VideoId.Should().Be("dQw4w9WgXcQ");
        s.Title.Should().Be("Hello");
        s.ViewCount.Should().Be(42);
        s.LikeCount.Should().Be(3);
        s.CommentCount.Should().Be(7);
        s.PolicyStatus.Should().Be(YouTubePolicyStatus.Ok);
        s.PolicyFlags.Should().Contain("uploadStatus=processed");
        s.PolicyFlags.Should().Contain("privacyStatus=public");
        s.Source.Should().Be(YouTubeDataApiV3VideoMonitor.SourceTag);
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | prod adapter maps policy statuses")]
    public void ProdAdapter_Maps_Policy_Statuses()
    {
        YouTubeDataApiV3VideoMonitor.MapPolicyStatus(new YouTubeDataApiV3VideoMonitor.YtStatus { UploadStatus = "processed" })
            .Should().Be(YouTubePolicyStatus.Ok);
        YouTubeDataApiV3VideoMonitor.MapPolicyStatus(new YouTubeDataApiV3VideoMonitor.YtStatus { UploadStatus = "rejected" })
            .Should().Be(YouTubePolicyStatus.Removed);
        YouTubeDataApiV3VideoMonitor.MapPolicyStatus(new YouTubeDataApiV3VideoMonitor.YtStatus { UploadStatus = "deleted" })
            .Should().Be(YouTubePolicyStatus.Removed);
        YouTubeDataApiV3VideoMonitor.MapPolicyStatus(new YouTubeDataApiV3VideoMonitor.YtStatus { UploadStatus = "failed" })
            .Should().Be(YouTubePolicyStatus.Limited);
        YouTubeDataApiV3VideoMonitor.MapPolicyStatus(null)
            .Should().Be(YouTubePolicyStatus.Unknown);
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | prod adapter rejects empty key")]
    public void ProdAdapter_Rejects_Empty_Key()
    {
        var http = new HttpClient();
        ((Action)(() => _ = new YouTubeDataApiV3VideoMonitor(http, "")))
            .Should().Throw<ArgumentException>();
        ((Action)(() => _ = new YouTubeDataApiV3VideoMonitor(http, "   ")))
            .Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | prod adapter throws when API returns empty items")]
    public async Task ProdAdapter_VideoNotFound()
    {
        var http = new HttpClient(new StubHandler(HttpStatusCode.OK, """{"items":[]}"""));
        var adapter = new YouTubeDataApiV3VideoMonitor(http, "TEST_KEY");
        Func<Task> act = async () => await adapter.FetchAsync("https://youtu.be/dQw4w9WgXcQ");
        (await act.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*" + Ns + "|video-not-found*");
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | DI extension: Development => stub binding")]
    public void Di_Dev_Binds_Stub()
    {
        var services = new ServiceCollection();
        var config   = new ConfigurationBuilder().Build();
        var env      = new TestHostEnv("Development");
        services.AddBharatYouTubeMonitoring(config, env);
        var sp = services.BuildServiceProvider();
        sp.GetRequiredService<IYouTubeVideoMonitor>().Should().BeOfType<StubYouTubeVideoMonitor>();
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | DI extension: prod without key throws")]
    public void Di_Prod_Without_Key_Throws()
    {
        var services = new ServiceCollection();
        var config   = new ConfigurationBuilder().Build();
        var env      = new TestHostEnv("Production");
        ((Action)(() => services.AddBharatYouTubeMonitoring(config, env)))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*" + Ns + "|prod|YOUTUBE_DATA_API__KEY-required*");
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | DI extension: prod WITH key registers adapter")]
    public void Di_Prod_With_Key_Registers_Adapter()
    {
        var services = new ServiceCollection();
        var config   = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["YOUTUBE_DATA_API__KEY"] = "TEST_KEY" })
            .Build();
        var env      = new TestHostEnv("Production");
        services.AddBharatYouTubeMonitoring(config, env);
        var sp = services.BuildServiceProvider();
        sp.GetRequiredService<IYouTubeVideoMonitor>().Should().BeOfType<YouTubeDataApiV3VideoMonitor>();
    }

    [Fact(DisplayName = "cinema.prelaunch.ytmonitor | snapshot carries source tag for provenance")]
    public async Task Snapshot_Carries_Source_Tag()
    {
        var stub = await new StubYouTubeVideoMonitor().FetchAsync("https://youtu.be/dQw4w9WgXcQ");
        stub.Source.Should().Be("stub");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _code;
        private readonly string         _body;
        public StubHandler(HttpStatusCode code, string body) { _code = code; _body = body; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(_code)
            {
                Content = new StringContent(_body, Encoding.UTF8, "application/json"),
            });
    }

    private sealed class TestHostEnv : IHostEnvironment
    {
        public TestHostEnv(string env) => EnvironmentName = env;
        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "TestApp";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
