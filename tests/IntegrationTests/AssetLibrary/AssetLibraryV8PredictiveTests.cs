// AL8 — Asset Library v2 · Predictive Pre-Generation gate suite.
//
// Pure deterministic — no clock, no PRNG.  50-job synthetic plan
// asserts: scheduler enqueues correct N specs, drainer drains
// deterministically, post-drain re-search returns Hit (not
// GenerationRequired) for every enqueued spec.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;
using SharedLibrary.Intelligence.Assets.V2.Predictive;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public sealed class AssetLibraryV8PredictiveTests
{
    // ─────────── helpers ───────────

    private sealed class InMemQueue : IAssetPredictiveQueue
    {
        private readonly List<GenerationSpec> _xs = new();
        private readonly object _lock = new();
        public bool Enqueue(GenerationSpec spec)
        {
            lock (_lock)
            {
                if (_xs.Contains(spec)) return false;
                _xs.Add(spec); return true;
            }
        }
        public IReadOnlyList<GenerationSpec> Dequeue(int max)
        {
            lock (_lock)
            {
                var n = Math.Min(max, _xs.Count);
                var batch = _xs.Take(n).ToList();
                _xs.RemoveRange(0, n);
                return batch;
            }
        }
        public IReadOnlyList<GenerationSpec> Pending() { lock (_lock) return _xs.ToList(); }
        public int Count { get { lock (_lock) return _xs.Count; } }
    }

    private sealed class InMemRegistry : IAssetRegistry
    {
        private readonly ConcurrentDictionary<string, AssetCandidate> _bySha = new();
        public AssetCandidate? TryGetBySha(string sha) => _bySha.TryGetValue(sha, out var v) ? v : null;
        public void Add(string sha, AssetCandidate c) { if (!_bySha.TryAdd(sha, c)) throw new InvalidOperationException(sha); }
        public IReadOnlyList<AssetCandidate> All() => _bySha.Values.ToList();
    }

    private sealed class NoopBlobs : IAssetBlobStore
    {
        public bool Exists(string sha) => false;
        public void Write(string sha, string rel, ReadOnlyMemory<byte> bytes) { /* in-mem only */ }
    }

    private sealed class FakeProducer : IAssetFactory
    {
        public int SubmitCount { get; private set; }
        public AssetFactoryResult Submit(GenerationSpec spec)
        {
            SubmitCount++;
            var name = string.IsNullOrWhiteSpace(spec.Name) ? $"asset_{spec.Kind}_{spec.Bcp47}" : spec.Name;
            var bytes = Encoding.UTF8.GetBytes($"al8-{spec.Kind}-{spec.Bcp47}-{name}");
            return new AssetFactoryResult.Produced(
                Asset: new AssetFactoryProduce(bytes, name, spec.RequiredCues.IsDefault ? ImmutableArray<string>.Empty : spec.RequiredCues),
                Reason: $"fake: {bytes.Length} bytes");
        }
    }

    private sealed class RefusingFactory : IAssetFactory
    {
        public AssetFactoryResult Submit(GenerationSpec spec)
            => new AssetFactoryResult.Refused("GPU offline");
    }

    private static AssetSearchSpec Spec(AssetKind3D kind, string bcp47, string? name = null)
        => new(kind, bcp47, name, null, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);

    private static IAssetCandidateSource Source(IAssetRegistry r)
        => new AssetSearcher.InMemoryCandidateSource(r.All().ToImmutableArray());

    // ─────────── Contracts / Ns ───────────

    [Fact] public void Scheduler_Ns_Is_Reason_Traced() => PredictiveScheduler.Ns.Should().Be("asset.predict.scheduler");
    [Fact] public void Drainer_Ns_Is_Reason_Traced()   => PredictiveDrainer.Ns.Should().Be("asset.predict.drainer");

    // ─────────── PredictiveScheduler ───────────

    [Fact]
    public void Scheduler_Empty_Plan_Returns_Empty_Demand()
    {
        var demands = PredictiveScheduler.PlanDemand(Source(new InMemRegistry()), ImmutableArray<PlannedJob>.Empty);
        demands.Should().BeEmpty();
    }

    [Fact]
    public void Scheduler_Missing_Asset_Yields_Enqueue()
    {
        var registry = new InMemRegistry();
        var plan = ImmutableArray.Create(
            new PlannedJob("J1", "story_a", "hi-IN",
                ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna"))));
        var demands = PredictiveScheduler.PlanDemand(Source(registry), plan);
        demands.Should().ContainSingle().Which.Should().BeOfType<PredictiveDemand.Enqueue>();
        demands[0].Reason.Should().Contain("asset.predict.scheduler").And.Contain("GenerationRequired");
    }

    [Fact]
    public void Scheduler_Existing_Asset_Yields_AlreadyCovered()
    {
        var registry = new InMemRegistry();
        var blobs = new NoopBlobs();
        var seedSpec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "krishna", null, ImmutableArray<string>.Empty);
        AssetRegistrar.Register(
            new AssetFactoryProduce(Encoding.UTF8.GetBytes("seed"), "krishna", ImmutableArray<string>.Empty),
            seedSpec, registry, blobs);

        var plan = ImmutableArray.Create(
            new PlannedJob("J1", "story_a", "hi-IN",
                ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna"))));
        var demands = PredictiveScheduler.PlanDemand(Source(registry), plan);
        demands.Single().Should().BeOfType<PredictiveDemand.AlreadyCovered>();
    }

    [Fact]
    public void Scheduler_HardBlocked_Never_Enqueued()
    {
        var registry = new InMemRegistry();
        var blobs = new NoopBlobs();
        // Seed a candidate that carries the cue we will hard-block.
        AssetRegistrar.Register(
            new AssetFactoryProduce(Encoding.UTF8.GetBytes("seed"), "demon",
                ImmutableArray.Create("violent")),
            new GenerationSpec(AssetKind3D.Rig, "hi-IN", "demon", null, ImmutableArray<string>.Empty),
            registry, blobs);

        var spec = new AssetSearchSpec(AssetKind3D.Rig, "hi-IN", "demon", null,
            ImmutableArray<string>.Empty, ImmutableArray.Create("violent"));
        var plan = ImmutableArray.Create(
            new PlannedJob("J1", "story_a", "hi-IN", ImmutableArray.Create(spec)));

        var demands = PredictiveScheduler.PlanDemand(Source(registry), plan);
        demands.Single().Should().BeOfType<PredictiveDemand.Blocked>();
        demands[0].Reason.Should().Contain("HardBlocked").And.Contain("never enqueued");
    }

    [Fact]
    public void Scheduler_Push_Returns_Newly_Added_Count()
    {
        var registry = new InMemRegistry();
        var queue = new InMemQueue();
        var spec = Spec(AssetKind3D.Rig, "hi-IN", "krishna");
        var plan = ImmutableArray.Create(
            new PlannedJob("J1", "story_a", "hi-IN", ImmutableArray.Create(spec, spec)));
        var demands = PredictiveScheduler.PlanDemand(Source(registry), plan);
        var added = PredictiveScheduler.Push(queue, demands);
        added.Should().Be(1, "duplicate spec must be deduped by the queue");
        queue.Count.Should().Be(1);
    }

    [Fact]
    public void Scheduler_Determinism_Same_Plan_Same_Output()
    {
        var registry = new InMemRegistry();
        var plan = ImmutableArray.Create(
            new PlannedJob("J1", "s", "hi-IN", ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "a"))),
            new PlannedJob("J2", "s", "ta-IN", ImmutableArray.Create(Spec(AssetKind3D.Prop, "ta-IN", "b"))));
        var d1 = PredictiveScheduler.PlanDemand(Source(registry), plan);
        var d2 = PredictiveScheduler.PlanDemand(Source(registry), plan);
        d1.Length.Should().Be(d2.Length);
        for (int i = 0; i < d1.Length; i++)
        {
            d1[i].GetType().Should().Be(d2[i].GetType());
            d1[i].Reason.Should().Be(d2[i].Reason);
        }
    }

    [Fact]
    public void Scheduler_Null_Args_Throw()
    {
        var registry = new InMemRegistry();
        ((Action)(() => PredictiveScheduler.PlanDemand(null!, ImmutableArray<PlannedJob>.Empty)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => PredictiveScheduler.PlanDemand(Source(registry), default)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => PredictiveScheduler.Push(null!, ImmutableArray<PredictiveDemand>.Empty)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => PredictiveScheduler.Push(new InMemQueue(), default)))
            .Should().Throw<ArgumentNullException>();
    }

    // ─────────── Queue dedupe ───────────

    [Fact]
    public void Queue_Dedupes_On_Spec_Equality()
    {
        var q = new InMemQueue();
        var s = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "x", null, ImmutableArray<string>.Empty);
        q.Enqueue(s).Should().BeTrue();
        q.Enqueue(s).Should().BeFalse(); // value-equal record
        q.Count.Should().Be(1);
    }

    // ─────────── PredictiveDrainer ───────────

    [Fact]
    public void Drainer_Empty_Queue_Returns_Empty_Report()
    {
        var report = PredictiveDrainer.Drain(new InMemQueue(), new FakeProducer(), new InMemRegistry(), new NoopBlobs(), budget: 10);
        report.Drained.Should().Be(0);
        report.Refused.Should().Be(0);
        report.RemainingPending.Should().Be(0);
    }

    [Fact]
    public void Drainer_Zero_Budget_Is_NoOp()
    {
        var q = new InMemQueue();
        q.Enqueue(new GenerationSpec(AssetKind3D.Rig, "hi-IN", "x", null, ImmutableArray<string>.Empty));
        var report = PredictiveDrainer.Drain(q, new FakeProducer(), new InMemRegistry(), new NoopBlobs(), budget: 0);
        report.Drained.Should().Be(0);
        report.RemainingPending.Should().Be(1);
        q.Count.Should().Be(1);
    }

    [Fact]
    public void Drainer_Drains_Up_To_Budget()
    {
        var q = new InMemQueue();
        for (int i = 0; i < 5; i++)
            q.Enqueue(new GenerationSpec(AssetKind3D.Rig, "hi-IN", $"x{i}", null, ImmutableArray<string>.Empty));
        var report = PredictiveDrainer.Drain(q, new FakeProducer(), new InMemRegistry(), new NoopBlobs(), budget: 3);
        report.Drained.Should().Be(3);
        report.RemainingPending.Should().Be(2);
    }

    [Fact]
    public void Drainer_Refused_Factory_Surfaces_FactoryRefused()
    {
        var q = new InMemQueue();
        q.Enqueue(new GenerationSpec(AssetKind3D.Rig, "hi-IN", "x", null, ImmutableArray<string>.Empty));
        var report = PredictiveDrainer.Drain(q, new RefusingFactory(), new InMemRegistry(), new NoopBlobs(), budget: 10);
        report.Drained.Should().Be(0);
        report.Refused.Should().Be(1);
        report.Entries.Single().Should().BeOfType<PredictiveDrainer.DrainEntry.FactoryRefused>();
        report.Entries[0].Reason.Should().Contain("GPU offline");
    }

    [Fact]
    public void Drainer_Negative_Budget_Throws()
    {
        ((Action)(() => PredictiveDrainer.Drain(new InMemQueue(), new FakeProducer(), new InMemRegistry(), new NoopBlobs(), -1)))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Drainer_Null_Args_Throw()
    {
        var q = new InMemQueue(); var f = new FakeProducer(); var r = new InMemRegistry(); var b = new NoopBlobs();
        ((Action)(() => PredictiveDrainer.Drain(null!, f, r, b, 1))).Should().Throw<ArgumentNullException>();
        ((Action)(() => PredictiveDrainer.Drain(q, null!, r, b, 1))).Should().Throw<ArgumentNullException>();
        ((Action)(() => PredictiveDrainer.Drain(q, f, null!, b, 1))).Should().Throw<ArgumentNullException>();
        ((Action)(() => PredictiveDrainer.Drain(q, f, r, null!, 1))).Should().Throw<ArgumentNullException>();
    }

    // ─────────── End-to-end: 50-job plan ───────────

    [Fact]
    public void EndToEnd_50_Job_Plan_Schedules_Drains_And_ReSearch_Hits()
    {
        // Build 50 jobs across 5 stories × 10 nativities.  Each job
        // requires one Rig of a unique (story, bcp47) → unique spec.
        var bcp47s = new[] { "hi-IN", "ta-IN", "te-IN", "bn-IN", "mr-IN", "gu-IN", "kn-IN", "ml-IN", "pa-IN", "or-IN" };
        var planB = ImmutableArray.CreateBuilder<PlannedJob>();
        for (int i = 0; i < 50; i++)
        {
            var bcp = bcp47s[i % bcp47s.Length];
            var name = $"hero_{i:D2}";
            var spec = Spec(AssetKind3D.Rig, bcp, name);
            planB.Add(new PlannedJob($"J{i:D2}", $"story_{i / 10}", bcp, ImmutableArray.Create(spec)));
        }
        var plan = planB.ToImmutable();

        var registry = new InMemRegistry();
        var blobs = new NoopBlobs();
        var queue = new InMemQueue();
        var factory = new FakeProducer();

        // 1. Scheduler: every spec missing → Enqueue.
        var demands = PredictiveScheduler.PlanDemand(Source(registry), plan);
        demands.Length.Should().Be(50);
        demands.OfType<PredictiveDemand.Enqueue>().Count().Should().Be(50);

        // 2. Push to queue.
        var added = PredictiveScheduler.Push(queue, demands);
        added.Should().Be(50);
        queue.Count.Should().Be(50);

        // 3. Drainer drains all 50 deterministically.
        var report = PredictiveDrainer.Drain(queue, factory, registry, blobs, budget: 50);
        report.Drained.Should().Be(50);
        report.Refused.Should().Be(0);
        report.RemainingPending.Should().Be(0);
        factory.SubmitCount.Should().Be(50);
        registry.All().Should().HaveCount(50);

        // 4. Re-plan against the now-populated registry → every demand is AlreadyCovered.
        var post = PredictiveScheduler.PlanDemand(Source(registry), plan);
        post.Length.Should().Be(50);
        post.OfType<PredictiveDemand.AlreadyCovered>().Count().Should().Be(50,
            "after drain, every previously-missing spec must re-search to a Hit / DegradedHit");

        // 5. Cold-start dies for planned work — re-Pushing produces 0 enqueues.
        var queue2 = new InMemQueue();
        PredictiveScheduler.Push(queue2, post).Should().Be(0);
        queue2.Count.Should().Be(0);
    }

    [Fact]
    public void EndToEnd_Determinism_Replay()
    {
        // Same plan, two parallel registries → identical demand sequence.
        var bcp47s = new[] { "hi-IN", "ta-IN", "te-IN" };
        var plan = ImmutableArray.CreateRange(
            Enumerable.Range(0, 9).Select(i =>
                new PlannedJob($"J{i}", $"s{i / 3}", bcp47s[i % 3],
                    ImmutableArray.Create(Spec(AssetKind3D.Rig, bcp47s[i % 3], $"name_{i}")))));

        var d1 = PredictiveScheduler.PlanDemand(Source(new InMemRegistry()), plan);
        var d2 = PredictiveScheduler.PlanDemand(Source(new InMemRegistry()), plan);
        d1.Length.Should().Be(d2.Length);
        for (int i = 0; i < d1.Length; i++)
            d1[i].Reason.Should().Be(d2[i].Reason);
    }
}
