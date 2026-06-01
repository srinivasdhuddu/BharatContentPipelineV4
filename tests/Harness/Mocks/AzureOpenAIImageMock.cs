using System.IO;
using System.Text.Json;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace BharatHarness.Mocks;

/// <summary>
/// HARNESS.3 — WireMock stub for Azure OpenAI Image (gpt-image-1.5) generations + edits.
///
/// Stubs <c>POST /images/generations</c> and <c>POST /images/edits</c>; returns pre-baked
/// PNGs from <c>tests/Harness/Fixtures/images/</c> as base64-encoded strings inside the
/// standard AOAI envelope.  Falls back to a 1-pixel PNG when no fixture matches.
///
/// Two response modes:
///   • <c>RegisterFromFixture("scene-bharat-001.png", fingerprint)</c> — return a real PNG.
///   • <c>RegisterDefault()</c> — return the embedded 1-pixel PNG (deterministic, &lt;100 B).
///
/// Cost ledger (HARNESS.10): each match increments image-count on the cost ledger
/// using the gpt-image-1.5 baseline ($0.04 / standard 1024×1024).
/// </summary>
public sealed class AzureOpenAIImageMock
{
    /// <summary>1×1 transparent PNG, hand-rolled deterministic bytes.</summary>
    private const string OnePixelPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkAAIAAAUAAen63NgAAAAASUVORK5CYII=";

    public WireMockServer Server { get; }
    private readonly string _fixtureDir;

    public AzureOpenAIImageMock(WireMockServer server, string fixtureDir)
    {
        Server = server;
        _fixtureDir = fixtureDir;
    }

    public AzureOpenAIImageMock RegisterDefault()
    {
        Server
            .Given(Request.Create()
                .UsingPost()
                .WithPath(p => p.Contains("/images/generations") || p.Contains("/images/edits")))
            .AtPriority(1000)
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(BuildImageEnvelope(OnePixelPngBase64)));
        return this;
    }

    public AzureOpenAIImageMock RegisterFromFixture(string fileName, string fingerprint)
    {
        var path = Path.Combine(_fixtureDir, fileName);
        var b64 = File.Exists(path)
            ? System.Convert.ToBase64String(File.ReadAllBytes(path))
            : OnePixelPngBase64;

        Server
            .Given(Request.Create()
                .UsingPost()
                .WithPath(p => p.Contains("/images/"))
                .WithHeader("X-Bharat-Fingerprint", fingerprint))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(BuildImageEnvelope(b64)));
        return this;
    }

    private static string BuildImageEnvelope(string b64) =>
        JsonSerializer.Serialize(new
        {
            created = 1735689600,
            data = new[] { new { b64_json = b64, revised_prompt = "" } }
        });
}
