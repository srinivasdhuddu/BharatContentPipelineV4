using System;
using System.IO;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.ApiGateway;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins Ocelot routes for the two
/// NarrativeService surfaces:
/// <list type="bullet">
///   <item><c>/api/conductor/{everything}</c> → <c>narrativeservice:8080</c>
///         (ADR-0012 chokepoint).</item>
///   <item><c>/api/audience-traces/{everything}</c> → <c>narrativeservice:8080</c>
///         (Phase I §H-4 publisher endpoint).</item>
/// </list>
/// Today these prefixes do not collide with any other route, so file-order
/// is informational rather than load-bearing — but the explicit specific
/// routes documented above keep the gateway in lockstep with NarrativeService
/// when new generic prefixes are added.
/// </summary>
public sealed class OcelotNarrativeRoutesTests
{
    private static readonly string Repo =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string ReadOcelot() =>
        File.ReadAllText(Path.Combine(Repo, "src/ApiGateway/ocelot.json"));

    [Fact]
    public void Ocelot_Has_Conductor_Route_To_NarrativeService()
    {
        var ocelot = ReadOcelot();
        ocelot.Should().Contain("/api/conductor/{everything}");
        ocelot.Should().Contain("\"narrativeservice\"");
    }

    [Fact]
    public void Ocelot_Has_AudienceTraces_Route_To_NarrativeService()
    {
        var ocelot = ReadOcelot();
        ocelot.Should().Contain("/api/audience-traces/{everything}");
        ocelot.Should().Contain("\"narrativeservice\"");
    }

    [Fact]
    public void Conductor_Route_Precedes_AudienceTraces_Route()
    {
        // Authoring convention — conductor (chokepoint) is documented as the
        // primary NarrativeService entry point, audience-traces is a sibling
        // surface; keep them in that order in the file.
        var ocelot = ReadOcelot();
        var conductor = ocelot.IndexOf("/api/conductor/{everything}", StringComparison.Ordinal);
        var traces    = ocelot.IndexOf("/api/audience-traces/{everything}", StringComparison.Ordinal);
        conductor.Should().BePositive();
        traces.Should().BePositive();
        conductor.Should().BeLessThan(traces);
    }
}
