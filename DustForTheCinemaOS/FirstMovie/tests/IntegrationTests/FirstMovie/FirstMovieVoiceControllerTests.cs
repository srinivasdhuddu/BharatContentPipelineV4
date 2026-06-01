// Cinema OS Phase X · M.1b.2 (KAN-21) — FirstMovieVoiceController unit tests.
//
// Drives the controller as a plain class (no TestServer). Stubs the
// voice-provider registry + provider so synthesis returns deterministic
// bytes, and asserts the controller resolves voiceSpeaker → preset →
// (provider, voiceId, language) correctly.

using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using SharedLibrary.Voice;
using ApiResponse = SharedLibrary.Models.ApiResponse<VoiceService.Controllers.FirstMovieVoiceController.FirstMovieSynthResultDto>;
using PresetsApiResponse = SharedLibrary.Models.ApiResponse<System.Collections.Generic.IEnumerable<VoiceService.Services.FirstMovieSpeakerPreset>>;
using VoiceService.Controllers;
using VoiceService.Services;
using VoiceService.Services.Providers;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieVoiceControllerTests
{
    [Fact]
    public async Task Synth_Returns400_WhenBodyMissing()
    {
        var ctrl = NewController(out _);
        var r = await ctrl.Synth(null!, CancellationToken.None);
        r.Should().BeOfType<BadRequestObjectResult>();
    }

    [Theory]
    [InlineData("",         "hello")]
    [InlineData("krishna",  "")]
    [InlineData("krishna",  "   ")]
    public async Task Synth_Returns400_WhenSpeakerOrTextMissing(string speaker, string text)
    {
        var ctrl = NewController(out _);
        var r = await ctrl.Synth(
            new FirstMovieVoiceController.FirstMovieSynthDto(speaker, text),
            CancellationToken.None);
        r.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Synth_Returns400_WhenVoiceSpeaker_IsUnknown()
    {
        var ctrl = NewController(out _);
        var r = await ctrl.Synth(
            new FirstMovieVoiceController.FirstMovieSynthDto("rama", "om namah shivaya"),
            CancellationToken.None);
        r.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Synth_Returns503_WhenIndicTts_NotRegistered()
    {
        var ctrl = NewController(out _, registerProvider: false);
        var r = await ctrl.Synth(
            new FirstMovieVoiceController.FirstMovieSynthDto("krishna", "hello"),
            CancellationToken.None);
        r.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(503);
    }

    [Fact]
    public async Task Synth_Returns503_WhenProvider_NotAvailable()
    {
        var ctrl = NewController(out _, providerAvailable: false);
        var r = await ctrl.Synth(
            new FirstMovieVoiceController.FirstMovieSynthDto("krishna", "hello"),
            CancellationToken.None);
        r.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(503);
    }

    [Theory]
    [InlineData("krishna",  "krishna-male-warm")]
    [InlineData("arjuna",   "arjuna-male-young")]
    [InlineData("narrator", "narrator-female-epic")]
    public async Task Synth_DispatchesPreset_VoiceId_To_IndicTts(string speaker, string expectedVoiceId)
    {
        var ctrl = NewController(out var stub);
        var r = await ctrl.Synth(
            new FirstMovieVoiceController.FirstMovieSynthDto(speaker, "Arise, Arjuna."),
            CancellationToken.None);

        var ok = r.Should().BeOfType<OkObjectResult>().Subject;
        var env = ok.Value.Should().BeOfType<ApiResponse>().Subject;
        env.Success.Should().BeTrue();
        env.Data!.VoiceSpeaker.Should().Be(speaker);
        env.Data.VoiceId.Should().Be(expectedVoiceId);
        env.Data.ProviderId.Should().Be("indic-tts");
        env.Data.Language.Should().Be("en-IN");
        env.Data.WavBase64.Should().NotBeNullOrEmpty();

        stub.LastRequest.Should().NotBeNull();
        stub.LastRequest!.VoiceId.Should().Be(expectedVoiceId);
        stub.LastRequest.Text.Should().Be("Arise, Arjuna.");
        stub.LastRequest.Language.Should().Be("en-IN");
    }

    [Fact]
    public async Task Synth_OverridesLanguage_WhenCallerProvidesOne()
    {
        var ctrl = NewController(out var stub);
        await ctrl.Synth(
            new FirstMovieVoiceController.FirstMovieSynthDto("krishna", "नमस्ते", Language: "hi-IN"),
            CancellationToken.None);
        stub.LastRequest!.Language.Should().Be("hi-IN");
    }

    [Fact]
    public void Presets_Endpoint_Lists_ThreeSpeakers()
    {
        var ctrl = NewController(out _);
        var ok = ctrl.Presets().Should().BeOfType<OkObjectResult>().Subject;
        var env = ok.Value.Should().BeOfType<PresetsApiResponse>().Subject;
        env.Data!.Select(p => p.SpeakerKey).OrderBy(s => s).Should().Equal("arjuna", "krishna", "narrator");
    }

    private static FirstMovieVoiceController NewController(
        out StubProvider stub,
        bool registerProvider = true,
        bool providerAvailable = true)
    {
        stub = new StubProvider(providerAvailable);
        var providers = registerProvider
            ? (IVoiceProvider[])new IVoiceProvider[] { stub }
            : Array.Empty<IVoiceProvider>();
        var registry = new VoiceProviderRegistry(providers);
        var sarvam = new SarvamVoiceService(
            new StubHttpClientFactory(),
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),
            NullLogger<SarvamVoiceService>.Instance);
        return new FirstMovieVoiceController(registry, sarvam, NullLogger<FirstMovieVoiceController>.Instance);
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class StubProvider : IVoiceProvider
    {
        public StubProvider(bool isAvailable) { IsAvailable = isAvailable; }
        public string Id => "indic-tts";
        public string DisplayName => "IndicTts (stub)";
        public bool IsAvailable { get; }
        public VoiceSynthesisRequest? LastRequest { get; private set; }
        public IReadOnlyList<VoiceDescriptor> ListVoices() => Array.Empty<VoiceDescriptor>();
        public Task<VoiceSynthesisResult> SynthesizeAsync(VoiceSynthesisRequest request, CancellationToken ct)
        {
            LastRequest = request;
            // 4 bytes = stand-in for a wav payload; real file path is GPU-only.
            var wav = new byte[] { 0x52, 0x49, 0x46, 0x46 }; // "RIFF"
            return Task.FromResult(new VoiceSynthesisResult(wav, 1.23, Id, request.VoiceId));
        }
    }
}
