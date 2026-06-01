using SharedLibrary.Events;
using SharedLibrary.Services;

namespace IntegrationTests;

/// <summary>
/// Slice 2 tests for <see cref="InMemoryJobEventStore"/>. The in-memory impl
/// exercises the contract shared with <c>SqlJobEventStore</c>: monotonic
/// sequencing, append-only ordering, and per-job isolation.
/// </summary>
public class JobEventStoreTests
{
    [Fact]
    public async Task AppendAsync_assigns_sequence_starting_at_one()
    {
        var store = new InMemoryJobEventStore();
        var jobId = Guid.NewGuid();

        var e1 = await store.AppendAsync(jobId, JobEventTypes.JobCreated);
        e1.Sequence.Should().Be(1);
        e1.JobId.Should().Be(jobId);
        e1.Type.Should().Be(JobEventTypes.JobCreated);
    }

    [Fact]
    public async Task AppendAsync_increments_sequence_monotonically_per_job()
    {
        var store = new InMemoryJobEventStore();
        var jobId = Guid.NewGuid();

        var e1 = await store.AppendAsync(jobId, JobEventTypes.JobCreated);
        var e2 = await store.AppendAsync(jobId, JobEventTypes.ScriptReady);
        var e3 = await store.AppendAsync(jobId, JobEventTypes.PlanBuilt, worldStateVersion: 2);

        e1.Sequence.Should().Be(1);
        e2.Sequence.Should().Be(2);
        e3.Sequence.Should().Be(3);
        e3.WorldStateVersion.Should().Be(2);
    }

    [Fact]
    public async Task Sequences_are_isolated_per_job()
    {
        var store = new InMemoryJobEventStore();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        (await store.AppendAsync(a, JobEventTypes.JobCreated)).Sequence.Should().Be(1);
        (await store.AppendAsync(b, JobEventTypes.JobCreated)).Sequence.Should().Be(1);
        (await store.AppendAsync(a, JobEventTypes.ScriptReady)).Sequence.Should().Be(2);
        (await store.AppendAsync(b, JobEventTypes.ScriptReady)).Sequence.Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_returns_events_in_sequence_order()
    {
        var store = new InMemoryJobEventStore();
        var jobId = Guid.NewGuid();

        await store.AppendAsync(jobId, JobEventTypes.JobCreated);
        await store.AppendAsync(jobId, JobEventTypes.ScriptReady);
        await store.AppendAsync(jobId, JobEventTypes.PlanBuilt);

        var events = await store.ReadAsync(jobId);
        events.Select(e => e.Sequence).Should().Equal(new long[] { 1, 2, 3 });
        events.Select(e => e.Type).Should().Equal(
            JobEventTypes.JobCreated, JobEventTypes.ScriptReady, JobEventTypes.PlanBuilt);
    }

    [Fact]
    public async Task NextSequenceAsync_reflects_current_state()
    {
        var store = new InMemoryJobEventStore();
        var jobId = Guid.NewGuid();

        (await store.NextSequenceAsync(jobId)).Should().Be(1);
        await store.AppendAsync(jobId, JobEventTypes.JobCreated);
        (await store.NextSequenceAsync(jobId)).Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_returns_empty_for_unknown_job()
    {
        var store = new InMemoryJobEventStore();
        var events = await store.ReadAsync(Guid.NewGuid());
        events.Should().BeEmpty();
    }

    [Fact]
    public async Task Concurrent_appends_on_same_job_produce_contiguous_sequences()
    {
        var store = new InMemoryJobEventStore();
        var jobId = Guid.NewGuid();

        const int N = 50;
        var tasks = Enumerable.Range(0, N)
            .Select(_ => store.AppendAsync(jobId, JobEventTypes.ScriptReady))
            .ToArray();
        await Task.WhenAll(tasks);

        var events = await store.ReadAsync(jobId);
        events.Should().HaveCount(N);
        events.Select(e => e.Sequence).Should().Equal(Enumerable.Range(1, N).Select(i => (long)i));
    }

    [Fact]
    public void JobEventTypes_vocabulary_has_no_duplicates()
    {
        // Lightweight guard: adding a new event type should not accidentally collide
        // with an existing constant (catches copy-paste bugs in the vocabulary).
        var values = typeof(JobEventTypes)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();

        values.Should().OnlyHaveUniqueItems();
        values.Should().Contain(JobEventTypes.JobCreated);
        values.Should().Contain(JobEventTypes.PlanLocked);
        values.Should().Contain(JobEventTypes.RenderCompleted);
    }
}
