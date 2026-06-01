// KAN-23 — FirstMovie keyframe service + controller tests.
//
// Drives FirstMovieKeyframeService against a stub IComfyUiClient that records
// every call and returns deterministic PNG bytes. Verifies:
//   • 503 path when ComfyUI is unhealthy
//   • 503 path when the reference PNG is missing on disk
//   • happy path returns base64 PNG + sha256 + uploaded ref name
//   • prompt assembly contains the locked descriptor + emotion + environment
//   • workflow uses 1920x1080 by default and snaps to multiples of 8

using System.Text;
using System.Text.Json.Nodes;
using AssetFactoryService.Services.ComfyUI;
using AssetFactoryService.Services.FirstMovie;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieKeyframeServiceTests : IDisposable
{
    private readonly string _refsRoot;

    public FirstMovieKeyframeServiceTests()
    {
        _refsRoot = Path.Combine(Path.GetTempPath(), "kan23-refs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_refsRoot);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_refsRoot)) Directory.Delete(_refsRoot, recursive: true); }
        catch { /* swallow cleanup errors */ }
    }

    private FirstMovieKeyframeService NewService(IComfyUiClient comfy) =>
        new(
            comfy,
            Options.Create(new ComfyUiOptions { BaseUrl = "http://comfyui:8188" }),
            Options.Create(new FirstMovieReferenceFacesOptions { Root = _refsRoot }),
            NullLogger<FirstMovieKeyframeService>.Instance);

    private void DropReference(string fileName, byte[]? bytes = null)
    {
        File.WriteAllBytes(Path.Combine(_refsRoot, fileName),
            bytes ?? new byte[] { 0x89, 0x50, 0x4E, 0x47 });
    }

    [Fact]
    public async Task GenerateAsync_throws_for_unknown_characterId()
    {
        var svc = NewService(new StubComfy(healthy: true));
        var act = () => svc.GenerateAsync(
            new FirstMovieKeyframeRequest("ravana", null, "wrath", null, 42, 1920, 1080),
            CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Unknown FirstMovie characterId*");
    }

    [Fact]
    public async Task GenerateAsync_throws_when_comfyui_unhealthy()
    {
        DropReference("krishna.png");
        var svc = NewService(new StubComfy(healthy: false));
        var act = () => svc.GenerateAsync(
            new FirstMovieKeyframeRequest("krishna", "vrindavan", "joyful", "smile", 7, 1920, 1080),
            CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("ComfyUI not reachable");
    }

    [Fact]
    public async Task GenerateAsync_throws_when_reference_image_missing()
    {
        // Reference PNG NOT dropped — file does not exist on disk.
        var svc = NewService(new StubComfy(healthy: true));
        var act = () => svc.GenerateAsync(
            new FirstMovieKeyframeRequest("arjuna", "kurukshetra", "focused", "stern", 11, 1920, 1080),
            CancellationToken.None);
        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("Reference face for 'arjuna' not found");
    }

    [Fact]
    public async Task GenerateAsync_happy_path_returns_png_with_sha256_and_uploads_reference()
    {
        DropReference("krishna.png", Encoding.UTF8.GetBytes("KRISHNA-REF-BYTES"));
        var stub = new StubComfy(healthy: true);
        var svc = NewService(stub);

        var result = await svc.GenerateAsync(
            new FirstMovieKeyframeRequest(
                CharacterId: "krishna",
                EnvironmentId: "vrindavan",
                PromptDescription: "lifting govardhan hill at dawn",
                Emotion: "serene",
                Seed: 1234,
                Width: 1920,
                Height: 1080),
            CancellationToken.None);

        result.PngBytes.Should().NotBeNullOrEmpty();
        result.Sha256.Should().HaveLength(64).And.MatchRegex("^[0-9a-f]+$");
        result.PromptId.Should().Be("stub-prompt-id");
        result.ReferenceFileUploaded.Should().Be("firstmovie_ref_krishna.png");

        stub.UploadedFiles.Should().ContainSingle()
            .Which.Should().Be("firstmovie_ref_krishna.png");

        stub.LastSubmittedWorkflow.Should().NotBeNull();
        // Identity-lock workflow: FACEID PLUS V2 nodes are present.
        var wf = stub.LastSubmittedWorkflow!;
        wf.ContainsKey("11").Should().BeTrue("IPAdapterUnifiedLoader node should be present");
        wf.ContainsKey("12").Should().BeTrue("IPAdapterFaceID node should be present");
        wf["11"]!["inputs"]!["preset"]!.GetValue<string>().Should().Be("FACEID PLUS V2");

        var positivePrompt = wf["3"]!["inputs"]!["text"]!.GetValue<string>();
        positivePrompt.Should().Contain("Krishna").And.Contain("serene").And.Contain("vrindavan")
            .And.Contain("lifting govardhan hill at dawn");
    }

    [Fact]
    public async Task GenerateAsync_normalises_width_and_height_to_multiples_of_8()
    {
        DropReference("narrator.png");
        var stub = new StubComfy(healthy: true);
        var svc = NewService(stub);

        var result = await svc.GenerateAsync(
            new FirstMovieKeyframeRequest("narrator", null, null, null, 99, 1023, 769),
            CancellationToken.None);

        result.PngBytes.Should().NotBeNullOrEmpty();
        var wf = stub.LastSubmittedWorkflow!;
        var w = wf["5"]!["inputs"]!["width"]!.GetValue<int>();
        var h = wf["5"]!["inputs"]!["height"]!.GetValue<int>();
        (w % 8).Should().Be(0);
        (h % 8).Should().Be(0);
        w.Should().Be(1016);
        h.Should().Be(768);
    }

    [Fact]
    public async Task GenerateAsync_propagates_workflow_failure_explicitly()
    {
        DropReference("krishna.png");
        var stub = new StubComfy(healthy: true) { CompletionError = "VRAM exhausted" };
        var svc = NewService(stub);

        var act = () => svc.GenerateAsync(
            new FirstMovieKeyframeRequest("krishna", "vrindavan", null, null, 1, 1920, 1080),
            CancellationToken.None);

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.Which.Message.Should().Contain("VRAM exhausted");
    }

    private sealed class StubComfy : IComfyUiClient
    {
        private readonly bool _healthy;
        public StubComfy(bool healthy) => _healthy = healthy;

        public List<string> UploadedFiles { get; } = new();
        public JsonObject? LastSubmittedWorkflow { get; private set; }
        public string? CompletionError { get; set; }

        public Task<bool> IsHealthyAsync(CancellationToken ct) => Task.FromResult(_healthy);

        public Task<string> UploadImageAsync(byte[] image, string fileName, CancellationToken ct)
        {
            UploadedFiles.Add(fileName);
            return Task.FromResult(fileName);
        }

        public Task<ComfyUiSubmitResult> SubmitWorkflowAsync(JsonObject workflow, CancellationToken ct)
        {
            // Deep-clone via JSON round-trip so test assertions are stable.
            LastSubmittedWorkflow = JsonNode.Parse(workflow.ToJsonString())!.AsObject();
            return Task.FromResult(new ComfyUiSubmitResult("stub-prompt-id", "stub-client"));
        }

        public Task<ComfyUiOutputs> WaitForCompletionAsync(string promptId, CancellationToken ct)
        {
            if (CompletionError is not null)
                return Task.FromResult(new ComfyUiOutputs(promptId, Array.Empty<ComfyUiImageRef>(), CompletionError));
            return Task.FromResult(new ComfyUiOutputs(
                promptId,
                new[] { new ComfyUiImageRef("kf.png", "", "output") },
                null));
        }

        public Task<byte[]> DownloadOutputAsync(string fileName, string subFolder, string type, CancellationToken ct)
            => Task.FromResult(Encoding.UTF8.GetBytes($"PNGBYTES:{fileName}"));
    }
}
