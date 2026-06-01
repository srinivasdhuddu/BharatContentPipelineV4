using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NarrativeService.Controllers;
using NarrativeService.Services.Audience;
using SharedLibrary.Narrative.Graph;
using Xunit;

namespace IntegrationTests.NarrativeService.Audience;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the HTTP shim over
/// <see cref="IAudienceTracePublisher"/>. Validates that each error
/// branch returns a 400 with a SharedLibrary <see cref="ApiResponse{T}"/>
/// envelope and that the success branch unwraps publisher.Written.
/// </summary>
public sealed class AudienceTracesControllerTests
{
    private static readonly Guid PlanId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid JobId  = Guid.Parse("66666666-6666-6666-6666-666666666666");

    private static AudienceTracesController NewController(IAudienceTracePublisher pub) =>
        new(pub, NullLogger<AudienceTracesController>.Instance);

    [Fact]
    public async Task Publish_Returns_Written_From_Publisher()
    {
        var stub = new StubPublisher(written: 7);
        var controller = NewController(stub);
        var request = new AudienceTracesController.PublishRequest(
            TestNarrativePlanBuilder.Linear("ctrl_plan_001"), PlanId, JobId);

        var result = await controller.Publish(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var env = ok.Value.Should().BeOfType<SharedLibrary.Models.ApiResponse<AudienceTracesController.PublishResponse>>().Subject;
        env.Success.Should().BeTrue();
        env.Data!.Written.Should().Be(7);

        stub.LastGraph.Should().NotBeNull();
        stub.LastPlanId.Should().Be(PlanId);
        stub.LastJobId.Should().Be(JobId);
    }

    [Fact]
    public async Task Publish_Returns_400_When_Body_Null()
    {
        var controller = NewController(new StubPublisher(0));
        var result = await controller.Publish(null!, CancellationToken.None);
        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Publish_Returns_400_When_Plan_Null()
    {
        var controller = NewController(new StubPublisher(0));
        var request = new AudienceTracesController.PublishRequest(null!, PlanId, JobId);
        var result = await controller.Publish(request, CancellationToken.None);
        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Publish_Returns_400_When_PlanId_Empty()
    {
        var controller = NewController(new StubPublisher(0));
        var request = new AudienceTracesController.PublishRequest(
            TestNarrativePlanBuilder.Linear("ctrl_plan_002"), Guid.Empty, JobId);
        var result = await controller.Publish(request, CancellationToken.None);
        result.Should().BeOfType<BadRequestObjectResult>();
    }

    private sealed class StubPublisher : IAudienceTracePublisher
    {
        private readonly int _written;
        public NarrativeGraph? LastGraph { get; private set; }
        public Guid LastPlanId { get; private set; }
        public Guid LastJobId  { get; private set; }

        public StubPublisher(int written) { _written = written; }

        public Task<int> PublishAsync(NarrativeGraph graph, Guid narrativePlanId, Guid jobId, CancellationToken ct = default)
        {
            LastGraph  = graph;
            LastPlanId = narrativePlanId;
            LastJobId  = jobId;
            return Task.FromResult(_written);
        }
    }
}
