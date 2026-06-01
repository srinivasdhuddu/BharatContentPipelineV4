using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using NarrativeService.Hubs;
using Xunit;

namespace IntegrationTests.NarrativeService.Hubs;

/// <summary>
/// BNOS Commit 9c — contract tests for <see cref="BrainHub"/> + the
/// <see cref="SignalRBrainHubBroadcaster"/>. We do not stand up a live
/// SignalR pipeline; we drive <see cref="IHubContext{THub}"/> through a
/// hand-rolled fake and assert the wire-shape contract.
/// </summary>
public sealed class BrainHubContractTests
{
    // ─── Shape-level contract ─────────────────────────────────────────────

    [Fact]
    public void Allowed_kinds_roster_is_locked()
    {
        BrainEventKinds.AllKinds.Should().BeEquivalentTo(new[]
        {
            "scoring-completed",
            "mutation-applied",
            "action-pending",
            "lens-snapshot",
            "whisper",
        }, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void Job_group_name_uses_stable_prefix()
    {
        BrainHub.JobGroupName("job-42").Should().Be("job:job-42");
        BrainHub.JobGroupPrefix.Should().Be("job:");
        BrainHub.BrainEventMethod.Should().Be("BrainEvent");
    }

    // ─── Broadcaster validation gates ─────────────────────────────────────

    [Fact]
    public async Task PublishAsync_rejects_null_event()
    {
        var (broadcaster, _) = NewBroadcaster();
        var act = () => broadcaster.PublishAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task PublishAsync_rejects_empty_jobId(string jobId)
    {
        var (broadcaster, _) = NewBroadcaster();
        var evt = new BrainEvent(jobId, BrainEventKinds.Whisper, 0, null);
        var act = () => broadcaster.PublishAsync(evt);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*JobId*");
    }

    [Fact]
    public async Task PublishAsync_rejects_unknown_kind()
    {
        var (broadcaster, _) = NewBroadcaster();
        var evt = new BrainEvent("job-1", "telepathy", 0, null);
        var act = () => broadcaster.PublishAsync(evt);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Unknown brain event kind*telepathy*");
    }

    [Fact]
    public async Task PublishAsync_rejects_negative_sequence()
    {
        var (broadcaster, _) = NewBroadcaster();
        var evt = new BrainEvent("job-1", BrainEventKinds.Whisper, -1, null);
        var act = () => broadcaster.PublishAsync(evt);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // ─── Wire contract — what reaches the SignalR client ──────────────────

    [Fact]
    public async Task PublishAsync_routes_to_correct_job_group_with_BrainEvent_method()
    {
        var (broadcaster, fake) = NewBroadcaster();
        var evt = new BrainEvent("job-77", BrainEventKinds.LensSnapshot, 3,
            new { Lens = "Mode", Value = "calm" });

        await broadcaster.PublishAsync(evt);

        fake.Sent.Should().HaveCount(1);
        var sent = fake.Sent[0];
        sent.Group.Should().Be("job:job-77");
        sent.Method.Should().Be("BrainEvent");
        sent.Args.Should().HaveCount(1);
        sent.Args[0].Should().BeOfType<BrainEvent>().Which.Should().BeEquivalentTo(evt);
    }

    [Fact]
    public async Task PublishAsync_preserves_sequence_ordering_per_job()
    {
        var (broadcaster, fake) = NewBroadcaster();

        for (long i = 0; i < 5; i++)
        {
            await broadcaster.PublishAsync(new BrainEvent("job-1", BrainEventKinds.Whisper, i, null));
        }

        fake.Sent.Select(s => ((BrainEvent)s.Args[0]).Sequence)
            .Should().Equal(0L, 1L, 2L, 3L, 4L);
    }

    [Fact]
    public async Task PublishAsync_isolates_jobs_into_separate_groups()
    {
        var (broadcaster, fake) = NewBroadcaster();

        await broadcaster.PublishAsync(new BrainEvent("job-A", BrainEventKinds.Whisper, 0, "a"));
        await broadcaster.PublishAsync(new BrainEvent("job-B", BrainEventKinds.Whisper, 0, "b"));

        fake.Sent.Select(s => s.Group).Should().Equal("job:job-A", "job:job-B");
    }

    // ─── Hub-side input validation ────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task JoinJob_rejects_blank_jobId(string? jobId)
    {
        var hub = new BrainHub();
        var act = () => hub.JoinJob(jobId!);
        await act.Should().ThrowAsync<HubException>();
    }

    // ─── Fakes ────────────────────────────────────────────────────────────

    private static (SignalRBrainHubBroadcaster broadcaster, FakeHubContext fake) NewBroadcaster()
    {
        var fake = new FakeHubContext();
        return (new SignalRBrainHubBroadcaster(fake), fake);
    }

    private sealed record SentCall(string Group, string Method, IReadOnlyList<object?> Args);

    private sealed class FakeHubContext : IHubContext<BrainHub>
    {
        public List<SentCall> Sent { get; } = new();

        public IHubClients Clients => new FakeClients(this);
        public IGroupManager Groups => throw new NotImplementedException();

        private sealed class FakeClients : IHubClients
        {
            private readonly FakeHubContext _ctx;
            public FakeClients(FakeHubContext ctx) => _ctx = ctx;

            public IClientProxy All => throw new NotImplementedException();
            public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotImplementedException();
            public IClientProxy Client(string connectionId) => throw new NotImplementedException();
            public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotImplementedException();
            public IClientProxy Group(string groupName) => new FakeProxy(_ctx, groupName);
            public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotImplementedException();
            public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotImplementedException();
            public IClientProxy User(string userId) => throw new NotImplementedException();
            public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotImplementedException();
        }

        private sealed class FakeProxy : IClientProxy
        {
            private readonly FakeHubContext _ctx;
            private readonly string _group;
            public FakeProxy(FakeHubContext ctx, string group) { _ctx = ctx; _group = group; }

            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                _ctx.Sent.Add(new SentCall(_group, method, args));
                return Task.CompletedTask;
            }
        }
    }
}
