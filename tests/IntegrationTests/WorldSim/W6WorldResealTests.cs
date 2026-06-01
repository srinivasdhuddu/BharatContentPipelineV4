// E14.W6 — World sim reseal (KAN-267). Closes KAN-194 epic.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.WorldSim.V1.Entity;
using SharedLibrary.Intelligence.WorldSim.V1.Event;
using SharedLibrary.Intelligence.WorldSim.V1.Run;
using SharedLibrary.Intelligence.WorldSim.V1.State;
using SharedLibrary.Intelligence.WorldSim.V1.Tick;
using Xunit;

namespace IntegrationTests.WorldSim;

[Trait("Phase", "Real-World-W6")]
public sealed class W6WorldResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record Bundle(
        ImmutableArray<WorldStateSnapshot> Snapshots,
        ImmutableArray<WorldTickReceipt> TickReceipts,
        ImmutableArray<ImmutableArray<WorldEvent>> EventsPerTick,
        WorldRunTimelineReceipt Timeline);

    private static WorldEntity Ent(string id, long mood = 0) =>
        WorldEntitySigner.Sign(
            WorldEntitySigner.Assemble(id, "char", 0, mood, ImmutableArray<MemoryFragment>.Empty),
            D, E, N);

    private static Bundle Build(
        string runId = "r-w6",
        int ticks = 6,
        long initialMood = 0,
        Weather? initWeather = null,
        ImmutableArray<ImmutableArray<WorldEvent>> overrideEvents = default)
    {
        var weather = initWeather ?? new Weather("sunny", 500_000L, 25_000_000L);
        var s0 = WorldStateSnapshotSigner.Sign(
            WorldStateSnapshotSigner.Assemble(
                runId, 0,
                ImmutableArray.Create(
                    Ent("e0", initialMood), Ent("e1"), Ent("e2"), Ent("e3")),
                weather, E, N),
            D, E, N);

        var snaps = ImmutableArray.CreateBuilder<WorldStateSnapshot>();
        snaps.Add(s0);
        var rcpts = ImmutableArray.CreateBuilder<WorldTickReceipt>();
        var perTick = ImmutableArray.CreateBuilder<ImmutableArray<WorldEvent>>();

        var s = s0;
        for (int t = 0; t < ticks; t++)
        {
            ImmutableArray<WorldEvent> events;
            if (!overrideEvents.IsDefault && t < overrideEvents.Length)
            {
                events = overrideEvents[t];
            }
            else
            {
                // Default deterministic pattern: one event per tick rotating targets.
                var target = "e" + (t % 4);
                var ev = WorldEventSigner.Sign(
                    WorldEventSigner.Assemble(
                        runId, $"ev{t}", t, "encounter", target, 50_000L * (t + 1),
                        $"AABB{t:X8}"),
                    D, E, N);
                events = ImmutableArray.Create(ev);
            }
            perTick.Add(events);
            var (next, rcpt) = WorldSimulator.Tick(s, events, D, E, N);
            snaps.Add(next);
            rcpts.Add(rcpt);
            s = next;
        }

        var timeline = WorldRunTimelineSigner.Sign(
            WorldRunTimelineSigner.Assemble(runId, rcpts.ToImmutable(), E, N),
            D, E, N);

        return new Bundle(snaps.ToImmutable(), rcpts.ToImmutable(), perTick.ToImmutable(), timeline);
    }

    [Fact]
    public void Full_Bundle_Verifies()
    {
        var b = Build();
        foreach (var s in b.Snapshots)
            WorldStateSnapshotSigner.Verify(s, E, N).Should().BeTrue();
        foreach (var r in b.TickReceipts)
            WorldSimulator.VerifyReceipt(r, E, N).Should().BeTrue();
        WorldRunTimelineSigner.Verify(b.Timeline, E, N).Should().BeTrue();
        b.Timeline.TickCount.Should().Be(6);
        b.Timeline.FromTick.Should().Be(0);
        b.Timeline.ToTick.Should().Be(6);
    }

    [Fact]
    public void Tick_Receipt_Chain_Matches_Snapshots()
    {
        var b = Build();
        for (int i = 0; i < b.TickReceipts.Length; i++)
        {
            b.TickReceipts[i].FromStateHashBlake2b.Should().Be(b.Snapshots[i].StateHashBlake2b);
            b.TickReceipts[i].ToStateHashBlake2b.Should().Be(b.Snapshots[i + 1].StateHashBlake2b);
            b.TickReceipts[i].FromTick.Should().Be(i);
            b.TickReceipts[i].ToTick.Should().Be(i + 1);
        }
    }

    [Fact]
    public void Determinism_Two_Runs_Same_Hashes()
    {
        var a = Build();
        var b = Build();
        a.Timeline.ReceiptHashBlake2b.Should().Be(b.Timeline.ReceiptHashBlake2b);
        a.Snapshots[^1].StateHashBlake2b.Should().Be(b.Snapshots[^1].StateHashBlake2b);
    }

    [Fact]
    public void Different_Initial_Mood_Diverges()
    {
        Build().Timeline.ReceiptHashBlake2b
            .Should().NotBe(Build(initialMood: 1).Timeline.ReceiptHashBlake2b);
    }

    [Fact]
    public void Different_Initial_Weather_Diverges()
    {
        Build().Timeline.ReceiptHashBlake2b
            .Should().NotBe(Build(initWeather: new Weather("storm", 9_000_000L, 0)).Timeline.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tamper_Mid_Snapshot_Breaks_Verify()
    {
        var b = Build();
        // Body tampered (TickIndex changed) — stored hash/sig no longer
        // match the canonical bytes, so verify fails.
        var tampered = b.Snapshots[3] with { TickIndex = 999 };
        WorldStateSnapshotSigner.Verify(tampered, E, N).Should().BeFalse();
        // And re-signing the tampered body yields a different StateHash
        // than the original receipt's FromStateHash for that tick.
        var resigned = WorldStateSnapshotSigner.Sign(
            tampered with { StateHashBlake2b = "", SignatureHex = "" },
            D, E, N);
        b.TickReceipts[3].FromStateHashBlake2b.Should().NotBe(resigned.StateHashBlake2b);
    }

    [Fact]
    public void Memory_Accumulates_Across_Ticks()
    {
        var b = Build();
        // Each entity is targeted on ticks where (t % 4) == entityIndex.
        var e0Final = b.Snapshots[^1].Entities.First(e => e.EntityId == "e0");
        // Default pattern hits e0 on ticks 0, 4 → 2 memory fragments.
        e0Final.Memory.Length.Should().Be(2);
        e0Final.MoodMicro.Should().Be(50_000L * 1 + 50_000L * 5);
        // e3 hit on ticks 3 only (since ticks < 6 means t in 0..5; 7 is out).
        var e3Final = b.Snapshots[^1].Entities.First(e => e.EntityId == "e3");
        e3Final.Memory.Length.Should().Be(1);
    }

    [Fact]
    public void Timeline_Merkle_Binds_Every_Tick_Receipt()
    {
        var b = Build();
        var recomputed = WorldRunTimelineSigner.Merkle(b.TickReceipts);
        b.Timeline.TicksMerkleHashBlake2b.Should().Be(recomputed);
        b.Timeline.TickCount.Should().Be(b.TickReceipts.Length);
    }

    [Fact]
    public void Ages_Advance_By_Exactly_One_Per_Tick()
    {
        var b = Build();
        foreach (var ent in b.Snapshots[^1].Entities)
            ent.AgeMicro.Should().Be(6_000_000L);
    }

    [Fact]
    public void Empty_Events_Run_Still_Closes_Cleanly()
    {
        var empty = ImmutableArray.CreateRange(
            Enumerable.Range(0, 3).Select(_ => ImmutableArray<WorldEvent>.Empty));
        var b = Build(ticks: 3, overrideEvents: empty);
        WorldRunTimelineSigner.Verify(b.Timeline, E, N).Should().BeTrue();
        b.Timeline.TickCount.Should().Be(3);
        foreach (var r in b.TickReceipts) r.EventCount.Should().Be(0);
    }
}
