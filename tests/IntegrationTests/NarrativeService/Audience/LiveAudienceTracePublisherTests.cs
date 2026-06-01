using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NarrativeService.Services.Audience;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Seeds;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.NarrativeService.Audience;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins <see cref="LiveAudienceTracePublisher"/>
/// composing the reference VM + deterministic simulator + a stub writer.
/// </summary>
public sealed class LiveAudienceTracePublisherTests
{
    private static readonly Guid PlanId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid JobId  = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private static LiveAudienceTracePublisher Build(out CapturingWriter writer)
    {
        writer = new CapturingWriter();
        return new LiveAudienceTracePublisher(
            new NarrativeVm(),
            new DeterministicAudienceSimulator(),
            writer);
    }

    [Fact]
    public async Task PublishAsync_Writes_One_Row_Per_VM_Step_And_Returns_Count()
    {
        var publisher = Build(out var writer);
        var graph = FishermanStormSeed.Build();

        var written = await publisher.PublishAsync(graph, PlanId, JobId);

        writer.Calls.Should().Be(1);
        writer.LastBatch.Should().NotBeNull();
        writer.LastBatch!.Count.Should().BeGreaterThan(0);
        written.Should().Be(writer.LastBatch.Count);
        for (var i = 0; i < writer.LastBatch.Count; i++)
        {
            writer.LastBatch[i].StepIndex.Should().Be(i);
            writer.LastBatch[i].NarrativePlanId.Should().Be(PlanId);
            writer.LastBatch[i].JobId.Should().Be(JobId);
            writer.LastBatch[i].SimulatorName.Should().Be("deterministic-audience-v1");
        }
    }

    [Fact]
    public async Task PublishAsync_Is_Deterministic_Across_Repeats()
    {
        var publisher1 = Build(out var w1);
        var publisher2 = Build(out var w2);
        var graph = FishermanStormSeed.Build();

        await publisher1.PublishAsync(graph, PlanId, JobId);
        await publisher2.PublishAsync(graph, PlanId, JobId);

        w1.LastBatch.Should().BeEquivalentTo(w2.LastBatch);
    }

    [Fact]
    public async Task PublishAsync_Throws_On_Empty_PlanId()
    {
        var publisher = Build(out _);
        var graph = FishermanStormSeed.Build();
        Func<Task> act = () => publisher.PublishAsync(graph, Guid.Empty, JobId);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task PublishAsync_Throws_On_Null_Graph()
    {
        var publisher = Build(out _);
        Func<Task> act = () => publisher.PublishAsync(null!, PlanId, JobId);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public void Ctor_Throws_On_Null_Dependencies()
    {
        var sim = new DeterministicAudienceSimulator();
        var writer = new CapturingWriter();
        var vm = new NarrativeVm();

        ((Action)(() => new LiveAudienceTracePublisher(null!, sim, writer)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => new LiveAudienceTracePublisher(vm, null!, writer)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => new LiveAudienceTracePublisher(vm, sim, null!)))
            .Should().Throw<ArgumentNullException>();
    }

    private sealed class CapturingWriter : IAudienceTraceWriter
    {
        public int Calls { get; private set; }
        public IReadOnlyList<AudienceTraceItem>? LastBatch { get; private set; }

        public Task<int> AppendBatchAsync(IReadOnlyList<AudienceTraceItem> items, CancellationToken ct = default)
        {
            Calls++;
            LastBatch = items;
            return Task.FromResult(items.Count);
        }
    }
}
