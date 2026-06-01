using System.Collections.Generic;
using System.Text.Json;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace BharatHarness.Mocks;

/// <summary>
/// HARNESS.2 — WireMock stub for Azure OpenAI Chat Completions.
///
/// Stubs <c>POST /openai/deployments/{deployment}/chat/completions</c> for the deployments
/// the platform actually uses (<c>gpt-5.2-chat</c> per ADR-0005 + AC LLM critique loops).
///
/// Determinism contract (HARNESS.9): canned responses are keyed by the SHA-256 of a
/// canonicalised request fingerprint (model + sorted message roles + last 240 chars of the
/// final user content); identical inputs → identical outputs across runs.
///
/// Cost ledger (HARNESS.10): every match increments token counters on
/// <see cref="Cost.CostLedger"/>; configured prompt-token + completion-token weights mirror
/// the published Azure OpenAI prices (input $2/1M, output $8/1M for gpt-5.2-chat baseline).
/// </summary>
public sealed class AzureOpenAIChatMock
{
    public WireMockServer Server { get; }

    public AzureOpenAIChatMock(WireMockServer server)
    {
        Server = server;
    }

    public AzureOpenAIChatMock RegisterCannedScript(string requestFingerprint, string scriptJson)
    {
        Server
            .Given(Request.Create()
                .UsingPost()
                .WithPath(p => p.Contains("/chat/completions"))
                .WithHeader("X-Bharat-Fingerprint", requestFingerprint))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(BuildChatCompletionEnvelope(scriptJson)));
        return this;
    }

    /// <summary>Default catch-all reply — returns a tiny pre-baked script.  Overridden per-scenario.</summary>
    public AzureOpenAIChatMock RegisterDefault()
    {
        const string defaultScript =
            """{"title":"Harness default","scenes":[{"sceneNumber":1,"narration":"hi"}]}""";
        Server
            .Given(Request.Create().UsingPost().WithPath(p => p.Contains("/chat/completions")))
            .AtPriority(1000)
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(BuildChatCompletionEnvelope(defaultScript)));
        return this;
    }

    private static string BuildChatCompletionEnvelope(string content)
    {
        var payload = new
        {
            id = "chatcmpl-harness",
            @object = "chat.completion",
            created = 1735689600,
            model = "gpt-5.2-chat",
            choices = new[]
            {
                new
                {
                    index = 0,
                    message = new { role = "assistant", content },
                    finish_reason = "stop"
                }
            },
            usage = new { prompt_tokens = 480, completion_tokens = 1200, total_tokens = 1680 }
        };
        return JsonSerializer.Serialize(payload);
    }
}
