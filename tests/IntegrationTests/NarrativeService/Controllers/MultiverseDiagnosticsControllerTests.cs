using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using NarrativeService.Controllers;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.NarrativeService.Controllers;

/// <summary>BNOS Post-G5 — pins <see cref="MultiverseDiagnosticsController"/>.</summary>
[Collection(nameof(IntegrationTests.Narrative.Multiverse.MultiverseTelemetryTestCollection))]
public sealed class MultiverseDiagnosticsControllerTests
{
    public MultiverseDiagnosticsControllerTests() => MultiverseTelemetry.ResetForTests();

    [Fact]
    public void Snapshot_Returns_Ok_With_Live_Counters()
    {
        MultiverseTelemetry.Record(4, 2, "inject_conflict", 0.7);
        var ctrl = new MultiverseDiagnosticsController();

        var result = ctrl.Snapshot().Result as OkObjectResult;
        result.Should().NotBeNull();
        var snap = result!.Value as MultiverseTelemetrySnapshot;
        snap.Should().NotBeNull();
        snap!.Invocations.Should().Be(1);
        snap.VariantsGenerated.Should().Be(4);
        snap.FrontierTotal.Should().Be(2);
        snap.WinsByMutator["inject_conflict"].Should().Be(1);
    }
}
