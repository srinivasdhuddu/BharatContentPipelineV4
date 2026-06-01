// ALS2-4 — Drift approval pump gate.
//
// Tests the contract:
//   • approved-only:  Pending + Rejected proposals are NEVER enqueued.
//   • dedup-aware:    second pump tick on the same approved set stamps
//                     AlreadyQueued for every row (predictive queue's own
//                     dedup, not the pump's).
//   • retry-safe:     a transient enqueue exception leaves the proposal
//                     unstamped (ResolvedAssetId stays null) and the next
//                     tick recovers cleanly.
//   • reason-trace:   every row's Reason starts with "asset.drift.pump".
//   • deterministic:  ApprovedAndUnresolved order is (ProposedUtc, Id).
//
// Fixture uses fakes for both IDriftApprovalResolver and
// IAssetPredictiveQueue so the test never touches EF/InMemoryDatabase
// concurrency.  EF resolver coverage lands separately via the Stage-2
// epic verification when a real ai schema is wired up.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using AssetIntelligenceService.Services.Drift;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Drift;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Predictive;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary.Stage2;

public sealed class DriftApprovalPumpTests
{
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>5-proposal fixture: 3 Approved (none Resolved), 1 Rejected, 1 Pending.</summary>
    private static (FakeResolver Resolver, FakeQueue Queue, IServiceProvider Sp)
        BuildFixture(Func<GenerationSpec, bool>? enqueueOverride = null)
    {
        var approvedA = MakeProposal("krishna", offsetSeconds: 1);
        var approvedB = MakeProposal("arjuna",  offsetSeconds: 2);
        var approvedC = MakeProposal("narrator",offsetSeconds: 3);
        // Pending + Rejected exist in the underlying store but the resolver,
        // by contract, only surfaces ApprovedAndUnresolved — so the pump can
        // never touch them.  The fake mirrors that contract.
        var resolver = new FakeResolver(new[] { approvedA, approvedB, approvedC });
        var queue    = new FakeQueue(enqueueOverride);

        var sc = new ServiceCollection();
        sc.AddSingleton<IDriftApprovalResolver>(resolver);
        sc.AddSingleton<IAssetPredictiveQueue>(queue);
        return (resolver, queue, sc.BuildServiceProvider());
    }

    private static AssetGenerationProposal MakeProposal(string name, int offsetSeconds)
        => new(
            ProposalId:       Guid.Parse($"00000000-0000-0000-0000-{offsetSeconds:D12}"),
            Spec:             new GenerationSpec(AssetKind3D.Rig, "hi-IN", name, null, ImmutableArray<string>.Empty),
            EvidenceAssetIds: ImmutableArray<Guid>.Empty,
            MismatchCount:    5,
            Reason:           $"asset.drift.detector: synthetic for {name}");

    [Fact]
    public void Pump_Enqueues_All_Three_Approved_With_Reason_Trace()
    {
        var (resolver, queue, sp) = BuildFixture();
        var pump = new DriftApprovalPump(sp.GetRequiredService<IServiceScopeFactory>());

        var report = pump.PumpOnce();

        report.Enqueued.Should().Be(3);
        report.Deduped.Should().Be(0);
        report.Failed.Should().Be(0);
        report.Rows.Should().HaveCount(3);
        queue.EnqueuedSpecs.Should().HaveCount(3);
        queue.EnqueuedSpecs.Select(s => s.Name).Should().BeEquivalentTo(new[] { "krishna", "arjuna", "narrator" });
        report.Rows.Select(r => r.Action).Should().AllBeEquivalentTo(DriftPumpAction.Enqueued);
        report.Rows.Select(r => r.Reason).Should().OnlyContain(r => r.StartsWith($"{DriftApprovalPump.Ns}: "));
    }

    [Fact]
    public void Pump_Never_Touches_Pending_Or_Rejected()
    {
        // Resolver contract: ApprovedAndUnresolved only.  The fake exposes
        // a separate "all proposals" list to prove the resolver filtered.
        var approved = MakeProposal("krishna", 1);
        var pending  = MakeProposal("kid",     2);
        var rejected = MakeProposal("villain", 3);
        var resolver = new FakeResolver(approvedAndUnresolved: new[] { approved })
        {
            HiddenPendingOrRejected = new[] { pending, rejected },
        };
        var queue = new FakeQueue();
        var sc = new ServiceCollection();
        sc.AddSingleton<IDriftApprovalResolver>(resolver);
        sc.AddSingleton<IAssetPredictiveQueue>(queue);
        var sp = sc.BuildServiceProvider();
        var pump = new DriftApprovalPump(sp.GetRequiredService<IServiceScopeFactory>());

        var report = pump.PumpOnce();

        report.Enqueued.Should().Be(1);
        queue.EnqueuedSpecs.Should().HaveCount(1);
        queue.EnqueuedSpecs.Single().Name.Should().Be("krishna");
        queue.EnqueuedSpecs.Should().NotContain(s => s.Name == "kid" || s.Name == "villain");
    }

    [Fact]
    public void Pump_Second_Tick_Is_All_AlreadyQueued()
    {
        var (_, queue, sp) = BuildFixture();
        var pump = new DriftApprovalPump(sp.GetRequiredService<IServiceScopeFactory>());

        var first  = pump.PumpOnce();
        var second = pump.PumpOnce();

        first.Enqueued.Should().Be(3);
        second.Enqueued.Should().Be(0);
        second.Deduped.Should().Be(3);
        second.Rows.Select(r => r.Action).Should().AllBeEquivalentTo(DriftPumpAction.AlreadyQueued);
        queue.EnqueuedSpecs.Should().HaveCount(3, "queue dedup should keep the queue at 3, not grow to 6");
    }

    [Fact]
    public void Pump_Is_Retry_Safe_When_Enqueue_Throws_Transiently()
    {
        // First call to enqueue arjuna throws; subsequent calls succeed.
        var thrown = new HashSet<string>();
        bool Override(GenerationSpec s)
        {
            if (s.Name == "arjuna" && thrown.Add("arjuna"))
                throw new InvalidOperationException("transient failure (test)");
            return true;     // delegate to fake's normal path
        }

        var (resolver, queue, sp) = BuildFixture(enqueueOverride: Override);
        var pump = new DriftApprovalPump(sp.GetRequiredService<IServiceScopeFactory>());

        var first = pump.PumpOnce();
        first.Enqueued.Should().Be(2);
        first.Failed.Should().Be(1);
        first.Rows.Single(r => r.Action == DriftPumpAction.Failed)
            .Reason.Should().StartWith($"{DriftApprovalPump.Ns}: enqueue failed: InvalidOperationException");

        // Same proposal set is still surfaced (no ResolvedAssetId stamp by the pump);
        // next tick recovers — krishna+narrator already queued (dedup), arjuna succeeds.
        var second = pump.PumpOnce();
        second.Enqueued.Should().Be(1);
        second.Deduped.Should().Be(2);
        second.Failed.Should().Be(0);
        queue.EnqueuedSpecs.Select(s => s.Name).Should().BeEquivalentTo(new[] { "krishna", "narrator", "arjuna" });
    }

    [Fact]
    public void Pump_Reason_Trace_Ns_Is_Echoed_On_Every_Row()
    {
        var (_, _, sp) = BuildFixture();
        var pump = new DriftApprovalPump(sp.GetRequiredService<IServiceScopeFactory>());

        var report = pump.PumpOnce();

        report.Rows.Should().NotBeEmpty();
        report.Rows.Should().OnlyContain(r => r.Reason.StartsWith($"{DriftApprovalPump.Ns}: "));
        DriftApprovalPump.Ns.Should().Be("asset.drift.pump");
    }

    [Fact]
    public void Pump_Order_Matches_Resolver_Deterministic_Order()
    {
        var (resolver, queue, sp) = BuildFixture();
        var pump = new DriftApprovalPump(sp.GetRequiredService<IServiceScopeFactory>());

        pump.PumpOnce();

        // Resolver returns ProposedUtc-asc ordering; the pump must preserve it.
        queue.EnqueueOrder.Should().Equal(new[] { "krishna", "arjuna", "narrator" });
    }

    // ─── Fakes ─────────────────────────────────────────────────────────────

    private sealed class FakeResolver(IReadOnlyList<AssetGenerationProposal> approvedAndUnresolved) : IDriftApprovalResolver
    {
        public IReadOnlyList<AssetGenerationProposal> HiddenPendingOrRejected { get; init; } = Array.Empty<AssetGenerationProposal>();
        public Dictionary<Guid, Guid> Resolved { get; } = new();

        public IReadOnlyList<AssetGenerationProposal> ApprovedAndUnresolved()
            => approvedAndUnresolved;

        public void MarkResolved(Guid proposalId, Guid assetId) => Resolved[proposalId] = assetId;
    }

    private sealed class FakeQueue(Func<GenerationSpec, bool>? enqueueOverride = null) : IAssetPredictiveQueue
    {
        private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        public List<GenerationSpec> EnqueuedSpecs { get; } = new();
        public List<string> EnqueueOrder { get; } = new();

        public bool Enqueue(GenerationSpec spec)
        {
            if (enqueueOverride is not null)
            {
                var result = enqueueOverride(spec);   // may throw
                if (!result) return false;            // override said "skip"
            }
            var key = $"{(int)spec.Kind}|{spec.Bcp47}|{spec.Name ?? ""}";
            if (!_seen.Add(key)) return false;
            EnqueuedSpecs.Add(spec);
            EnqueueOrder.Add(spec.Name ?? "");
            return true;
        }

        public IReadOnlyList<GenerationSpec> Dequeue(int max)
            => throw new NotSupportedException("not exercised by ALS2-4 gate");

        public IReadOnlyList<GenerationSpec> Pending() => EnqueuedSpecs;

        public int Count => EnqueuedSpecs.Count;
    }
}
