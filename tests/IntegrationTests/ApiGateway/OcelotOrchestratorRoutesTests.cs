using System;
using System.IO;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.ApiGateway;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the gateway path that exposes
/// <c>OrchestratorService.Controllers.ConductAndTraceController</c>
/// (<c>POST /api/orchestrator/conduct-and-trace/execute</c>).
///
/// <para>
/// The controller is reached via the existing
/// <c>/api/orchestrator/{everything}</c> catch-all so no new route is
/// needed; these tests guard against accidental shadowing or method
/// pruning in future ocelot edits.
/// </para>
/// </summary>
public sealed class OcelotOrchestratorRoutesTests
{
    private static readonly string Repo =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string ReadOcelot() =>
        File.ReadAllText(Path.Combine(Repo, "src/ApiGateway/ocelot.json"));

    private static JsonElement ReadOcelotRoot() =>
        JsonDocument.Parse(ReadOcelot()).RootElement;

    [Fact]
    public void Ocelot_Has_Orchestrator_CatchAll_To_OrchestratorService()
    {
        var ocelot = ReadOcelot();
        ocelot.Should().Contain("/api/orchestrator/{everything}");
        ocelot.Should().Contain("\"orchestratorservice\"");
    }

    [Fact]
    public void Orchestrator_CatchAll_Accepts_Post()
    {
        // The conduct-and-trace endpoint is POST-only. Make sure the catch-all
        // hasn't been pruned to GET-only by an over-eager edit.
        var routes = ReadOcelotRoot().GetProperty("Routes");

        var found = false;
        foreach (var route in routes.EnumerateArray())
        {
            if (!route.TryGetProperty("UpstreamPathTemplate", out var path)) continue;
            if (path.GetString() != "/api/orchestrator/{everything}") continue;

            found = true;
            var methods = route.GetProperty("UpstreamHttpMethod");
            var sawPost = false;
            foreach (var m in methods.EnumerateArray())
                if (string.Equals(m.GetString(), "POST", StringComparison.OrdinalIgnoreCase))
                    sawPost = true;
            sawPost.Should().BeTrue("ConductAndTraceController.Execute is HttpPost");
        }
        found.Should().BeTrue("/api/orchestrator/{everything} must exist");
    }

    [Fact]
    public void No_Earlier_Route_Shadows_Conduct_And_Trace_Path()
    {
        // Ocelot matches by file order. Any route appearing BEFORE the
        // orchestrator catch-all whose UpstreamPathTemplate would also match
        // /api/orchestrator/conduct-and-trace/execute would shadow our route.
        var routes = ReadOcelotRoot().GetProperty("Routes");

        var earlierTemplates = new System.Collections.Generic.List<string>();
        foreach (var route in routes.EnumerateArray())
        {
            if (!route.TryGetProperty("UpstreamPathTemplate", out var path)) continue;
            var template = path.GetString();
            if (template == "/api/orchestrator/{everything}") break;
            if (!string.IsNullOrEmpty(template)) earlierTemplates.Add(template!);
        }

        // None of the earlier templates may begin with /api/orchestrator/
        // (Ocelot's prefix-with-placeholder semantics).
        earlierTemplates.Should().NotContain(t =>
            t.StartsWith("/api/orchestrator/", StringComparison.OrdinalIgnoreCase));
    }
}
