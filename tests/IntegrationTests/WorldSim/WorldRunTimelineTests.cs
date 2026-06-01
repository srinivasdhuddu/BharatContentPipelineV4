// E14.W5 — Run timeline (KAN-266).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.WorldSim.V1.Entity;
using SharedLibrary.Intelligence.WorldSim.V1.Event;
using SharedLibrary.Intelligence.WorldSim.V1.Run;
using SharedLibrary.Intelligence.WorldSim.V1.State;
using SharedLibrary.Intelligence.WorldSim.V1.Tick;
using Xunit;

namespace IntegrationTests.WorldSim;

[Trait("Phase", "Real-World-W5")]
public sealed class WorldRunTimelineTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Run = "r-w";

    private static WorldEntity Ent(string id) =>
        WorldEntitySigner.Sign(
            WorldEntitySigner.Assemble(id, "char", 0, 0, ImmutableArray<MemoryFragment>.Empty),
            D, E, N);

    private static WorldStateSnapshot State0(string run = Run) =>
        WorldStateSnapshotSigner.Sign(
            WorldStateSnapshotSigner.Assemble(
                run, 0, ImmutableArray.Create(Ent("e0")),
                new Weather("sunny", 500_000L, 25_000_000L), E, N),
            D, E, N);

    private static ImmutableArray<WorldTickReceipt> Run3()
    {
        var s = State0();
        var ticks = ImmutableArray.CreateBuilder<WorldTickReceipt>();
        for (int i = 0; i < 3; i++)
        {
            var (next, rcpt) = WorldSimulator.Tick(s, ImmutableArray<WorldEvent>.Empty, D, E, N);
            ticks.Add(rcpt);
            s = next;
        }
        return ticks.ToImmutable();
    }

    private static WorldRunTimelineReceipt SignedTimeline() =>
        WorldRunTimelineSigner.Sign(
            WorldRunTimelineSigner.Assemble(Run, Run3(), E, N),
            D, E, N);

    [Fact]
    public void Signed_Timeline_Verifies()
    {
        var t = SignedTimeline();
        WorldRunTimelineSigner.Verify(t, E, N).Should().BeTrue();
        t.TickCount.Should().Be(3);
        t.FromTick.Should().Be(0);
        t.ToTick.Should().Be(3);
        t.Schema.Should().Be(WorldRunTimelineReceipt.SchemaTag);
    }

    [Fact]
    public void Refuses_Run_Id_Empty()
    {
        Action a = () => WorldRunTimelineSigner.Assemble("", Run3(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.run|run-id-empty");
    }

    [Fact]
    public void Refuses_Ticks_Default()
    {
        Action a = () => WorldRunTimelineSigner.Assemble(Run, default, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.run|ticks-default");
    }

    [Fact]
    public void Refuses_Ticks_Empty()
    {
        Action a = () => WorldRunTimelineSigner.Assemble(Run, ImmutableArray<WorldTickReceipt>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.run|ticks-empty");
    }

    [Fact]
    public void Refuses_Tick_Unsigned()
    {
        var ticks = Run3();
        var bad = ticks.SetItem(0, ticks[0] with { SignatureHex = "" });
        Action a = () => WorldRunTimelineSigner.Assemble(Run, bad, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.run|tick-unsigned");
    }

    [Fact]
    public void Refuses_Tick_RunId_Mismatch()
    {
        var ticks = Run3();
        Action a = () => WorldRunTimelineSigner.Assemble("other", ticks, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.run|tick-runid-mismatch");
    }

    [Fact]
    public void Refuses_Tick_Chain_Broken()
    {
        // Build a separate single tick starting from tick 5 to inject a gap.
        var s5snap = WorldStateSnapshotSigner.Sign(
            WorldStateSnapshotSigner.Assemble(
                Run, 5, ImmutableArray.Create(Ent("e0")),
                new Weather("sunny", 500_000L, 25_000_000L), E, N),
            D, E, N);
        var (_, gap) = WorldSimulator.Tick(s5snap, ImmutableArray<WorldEvent>.Empty, D, E, N);
        var ticks = Run3();
        var broken = ticks.Add(gap);
        Action a = () => WorldRunTimelineSigner.Assemble(Run, broken, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.run|tick-chain-broken");
    }

    [Fact]
    public void Different_Tick_Order_Different_Merkle()
    {
        var ticks = Run3();
        var swapped = ImmutableArray.Create(ticks[1], ticks[0], ticks[2]);
        // swapped also breaks the chain but we just compare Merkle pre-validation.
        WorldRunTimelineSigner.Merkle(ticks).Should().NotBe(WorldRunTimelineSigner.Merkle(swapped));
    }

    [Fact]
    public void Determinism_Same_Run_Same_Hash()
    {
        SignedTimeline().ReceiptHashBlake2b.Should().Be(SignedTimeline().ReceiptHashBlake2b);
    }

    [Fact]
    public void Tamper_TickCount_Breaks_Verify()
    {
        var t = SignedTimeline();
        WorldRunTimelineSigner.Verify(t with { TickCount = t.TickCount + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Timeline_Verify_False()
    {
        var t = SignedTimeline();
        WorldRunTimelineSigner.Verify(t with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Single_Tick_Timeline_Valid()
    {
        var (next, rcpt) = WorldSimulator.Tick(State0(), ImmutableArray<WorldEvent>.Empty, D, E, N);
        var t = WorldRunTimelineSigner.Sign(
            WorldRunTimelineSigner.Assemble(Run, ImmutableArray.Create(rcpt), E, N),
            D, E, N);
        WorldRunTimelineSigner.Verify(t, E, N).Should().BeTrue();
        t.TickCount.Should().Be(1);
        t.FromTick.Should().Be(0);
        t.ToTick.Should().Be(1);
    }
}
