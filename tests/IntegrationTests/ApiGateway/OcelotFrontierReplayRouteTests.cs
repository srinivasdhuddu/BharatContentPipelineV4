using System.IO;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.ApiGateway;

/// <summary>
/// BNOS Phase I §H-3 — pins Ocelot's routing decision for the FrontierReplay
/// surface. The IntelligenceService-owned <c>/api/intel/frontier-replay/*</c>
/// route MUST appear in the file BEFORE the generic
/// <c>/api/intel/{everything}</c> route (which fans out to
/// SceneIntelligenceService) so Ocelot picks the more-specific upstream first.
/// </summary>
public sealed class OcelotFrontierReplayRouteTests
{
    private static readonly string Repo =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void Ocelot_Has_FrontierReplay_Route_To_IntelligenceService()
    {
        var ocelot = File.ReadAllText(Path.Combine(Repo, "src/ApiGateway/ocelot.json"));
        ocelot.Should().Contain("/api/intel/frontier-replay/{everything}");
        ocelot.Should().Contain("\"intelligenceservice\"");
    }

    [Fact]
    public void FrontierReplay_Route_Precedes_Generic_Intel_Route()
    {
        var ocelot = File.ReadAllText(Path.Combine(Repo, "src/ApiGateway/ocelot.json"));
        var specific = ocelot.IndexOf("/api/intel/frontier-replay/{everything}", System.StringComparison.Ordinal);
        var generic  = ocelot.IndexOf("\"/api/intel/{everything}\"",              System.StringComparison.Ordinal);

        specific.Should().BePositive("the specific frontier-replay route must be present");
        generic.Should().BePositive("the generic /api/intel/* fall-through route must remain");
        specific.Should().BeLessThan(generic,
            "Ocelot picks the first matching upstream — frontier-replay must come first.");
    }
}
