// E14.W4 — Tick advance (KAN-265).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.WorldSim.V1.Entity;
using SharedLibrary.Intelligence.WorldSim.V1.Event;
using SharedLibrary.Intelligence.WorldSim.V1.State;
using SharedLibrary.Intelligence.WorldSim.V1.Tick;
using Xunit;

namespace IntegrationTests.WorldSim;

[Trait("Phase", "Real-World-W4")]
public sealed class WorldSimulatorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Run = "r-w";

    private static WorldEntity Ent(string id, long age = 0, long mood = 0) =>
        WorldEntitySigner.Sign(
            WorldEntitySigner.Assemble(id, "char", age, mood, ImmutableArray<MemoryFragment>.Empty),
            D, E, N);

    private static WorldStateSnapshot State0() =>
        WorldStateSnapshotSigner.Sign(
            WorldStateSnapshotSigner.Assemble(
                Run, 0,
                ImmutableArray.Create(Ent("e0"), Ent("e1")),
                new Weather("sunny", 500_000L, 25_000_000L),
                E, N),
            D, E, N);

    private static WorldEvent Ev(string id, string target, long delta, int atTick = 0) =>
        WorldEventSigner.Sign(
            WorldEventSigner.Assemble(Run, id, atTick, "encounter", target, delta, "AABB" + id),
            D, E, N);

    [Fact]
    public void Tick_Empty_Events_Advances_Age_Only()
    {
        var (next, rcpt) = WorldSimulator.Tick(State0(), ImmutableArray<WorldEvent>.Empty, D, E, N);
        next.TickIndex.Should().Be(1);
        WorldStateSnapshotSigner.Verify(next, E, N).Should().BeTrue();
        WorldSimulator.VerifyReceipt(rcpt, E, N).Should().BeTrue();
        next.Entities[0].AgeMicro.Should().Be(1_000_000L);
        next.Entities[0].MoodMicro.Should().Be(0);
        rcpt.EventCount.Should().Be(0);
        rcpt.FromTick.Should().Be(0);
        rcpt.ToTick.Should().Be(1);
    }

    [Fact]
    public void Tick_Applies_Mood_Delta_And_Memory_Append()
    {
        var events = ImmutableArray.Create(Ev("ev0", "e0", 250_000L));
        var (next, rcpt) = WorldSimulator.Tick(State0(), events, D, E, N);
        next.Entities[0].MoodMicro.Should().Be(250_000L);
        next.Entities[0].Memory.Length.Should().Be(1);
        next.Entities[0].Memory[0].ContentHashBlake2b.Should().Be("AABBev0");
        next.Entities[1].MoodMicro.Should().Be(0);
        rcpt.EventCount.Should().Be(1);
    }

    [Fact]
    public void Two_Events_Same_Target_Sum_Mood()
    {
        var events = ImmutableArray.Create(
            Ev("a", "e0", 100_000L),
            Ev("b", "e0", -30_000L));
        var (next, _) = WorldSimulator.Tick(State0(), events, D, E, N);
        next.Entities[0].MoodMicro.Should().Be(70_000L);
        next.Entities[0].Memory.Length.Should().Be(2);
    }

    [Fact]
    public void Tick_Determinism_Same_Input_Same_Output()
    {
        var events = ImmutableArray.Create(Ev("e", "e1", 50_000L));
        var (n1, r1) = WorldSimulator.Tick(State0(), events, D, E, N);
        var (n2, r2) = WorldSimulator.Tick(State0(), events, D, E, N);
        n1.StateHashBlake2b.Should().Be(n2.StateHashBlake2b);
        r1.ReceiptHashBlake2b.Should().Be(r2.ReceiptHashBlake2b);
    }

    [Fact]
    public void Receipt_Binds_From_And_To_State()
    {
        var s = State0();
        var (next, rcpt) = WorldSimulator.Tick(s, ImmutableArray<WorldEvent>.Empty, D, E, N);
        rcpt.FromStateHashBlake2b.Should().Be(s.StateHashBlake2b);
        rcpt.ToStateHashBlake2b.Should().Be(next.StateHashBlake2b);
    }

    [Fact]
    public void Refuses_Snapshot_Unsigned()
    {
        var bad = State0() with { SignatureHex = "" };
        Action a = () => WorldSimulator.Tick(bad, ImmutableArray<WorldEvent>.Empty, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.tick|snapshot-unsigned");
    }

    [Fact]
    public void Refuses_Events_Default()
    {
        Action a = () => WorldSimulator.Tick(State0(), default, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.tick|events-default");
    }

    [Fact]
    public void Refuses_Event_Unsigned()
    {
        var bad = ImmutableArray.Create(Ev("x", "e0", 1) with { SignatureHex = "" });
        Action a = () => WorldSimulator.Tick(State0(), bad, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.tick|event-unsigned");
    }

    [Fact]
    public void Refuses_Event_Run_Id_Mismatch()
    {
        var bad = ImmutableArray.Create(
            WorldEventSigner.Sign(
                WorldEventSigner.Assemble("other-run", "x", 0, "k", "e0", 1, "p"),
                D, E, N));
        Action a = () => WorldSimulator.Tick(State0(), bad, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.tick|event-run-id-mismatch");
    }

    [Fact]
    public void Refuses_Event_Tick_Mismatch()
    {
        var bad = ImmutableArray.Create(Ev("x", "e0", 1, atTick: 5));
        Action a = () => WorldSimulator.Tick(State0(), bad, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.tick|event-tick-mismatch");
    }

    [Fact]
    public void Refuses_Event_Target_Missing()
    {
        var bad = ImmutableArray.Create(Ev("x", "ghost", 1));
        Action a = () => WorldSimulator.Tick(State0(), bad, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.tick|event-target-missing");
    }

    [Fact]
    public void Different_Events_Diverge_State_Hash()
    {
        var (n1, _) = WorldSimulator.Tick(State0(), ImmutableArray.Create(Ev("a", "e0", 100)), D, E, N);
        var (n2, _) = WorldSimulator.Tick(State0(), ImmutableArray.Create(Ev("a", "e0", 200)), D, E, N);
        n1.StateHashBlake2b.Should().NotBe(n2.StateHashBlake2b);
    }
}
