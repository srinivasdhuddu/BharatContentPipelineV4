// E14.W2 — World state snapshot v1 (KAN-263).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.WorldSim.V1.Entity;
using SharedLibrary.Intelligence.WorldSim.V1.State;
using Xunit;

namespace IntegrationTests.WorldSim;

[Trait("Phase", "Real-World-W2")]
public sealed class WorldStateSnapshotTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static WorldEntity Ent(string id, long age = 0, long mood = 0) =>
        WorldEntitySigner.Sign(
            WorldEntitySigner.Assemble(id, "char", age, mood, ImmutableArray<MemoryFragment>.Empty),
            D, E, N);

    private static Weather Sunny() => new("sunny", 500_000L, 25_000_000L);

    private static ImmutableArray<WorldEntity> TwoEnts() =>
        ImmutableArray.Create(Ent("e0"), Ent("e1"));

    private static WorldStateSnapshot SignedState(int tick = 0) =>
        WorldStateSnapshotSigner.Sign(
            WorldStateSnapshotSigner.Assemble("r-w", tick, TwoEnts(), Sunny(), E, N),
            D, E, N);

    [Fact]
    public void Signed_State_Verifies()
    {
        var s = SignedState();
        WorldStateSnapshotSigner.Verify(s, E, N).Should().BeTrue();
        s.Schema.Should().Be(WorldStateSnapshot.SchemaTag);
        s.Entities.Length.Should().Be(2);
    }

    [Fact]
    public void Refuses_Run_Id_Empty()
    {
        Action a = () => WorldStateSnapshotSigner.Assemble("", 0, TwoEnts(), Sunny(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|run-id-empty");
    }

    [Fact]
    public void Refuses_Tick_Negative()
    {
        Action a = () => WorldStateSnapshotSigner.Assemble("r", -1, TwoEnts(), Sunny(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|tick-negative");
    }

    [Fact]
    public void Refuses_Entities_Default()
    {
        Action a = () => WorldStateSnapshotSigner.Assemble("r", 0, default, Sunny(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|entities-default");
    }

    [Fact]
    public void Refuses_Entities_Empty()
    {
        Action a = () => WorldStateSnapshotSigner.Assemble("r", 0, ImmutableArray<WorldEntity>.Empty, Sunny(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|entities-empty");
    }

    [Fact]
    public void Refuses_Entity_Unsigned()
    {
        var bad = ImmutableArray.Create(Ent("e0") with { SignatureHex = "" });
        Action a = () => WorldStateSnapshotSigner.Assemble("r", 0, bad, Sunny(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|entity-unsigned");
    }

    [Fact]
    public void Refuses_Duplicate_Entity_Id()
    {
        var bad = ImmutableArray.Create(Ent("e0"), Ent("e0"));
        Action a = () => WorldStateSnapshotSigner.Assemble("r", 0, bad, Sunny(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|duplicate-entity-id");
    }

    [Fact]
    public void Refuses_Weather_Kind_Empty()
    {
        Action a = () => WorldStateSnapshotSigner.Assemble("r", 0, TwoEnts(), new Weather("", 0, 0), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|weather-kind-empty");
    }

    [Fact]
    public void Refuses_Weather_Intensity_Negative()
    {
        Action a = () => WorldStateSnapshotSigner.Assemble("r", 0, TwoEnts(), new Weather("rain", -1, 0), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.state|weather-intensity-negative");
    }

    [Fact]
    public void Different_Tick_Different_State_Hash()
    {
        SignedState(0).StateHashBlake2b.Should().NotBe(SignedState(1).StateHashBlake2b);
    }

    [Fact]
    public void Tamper_Weather_Breaks_Verify()
    {
        var s = SignedState();
        WorldStateSnapshotSigner.Verify(s with { Weather = new Weather("storm", 9_000_000L, 0) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Rejects_Default_Entities()
    {
        var s = SignedState();
        WorldStateSnapshotSigner.Verify(s with { Entities = default }, E, N).Should().BeFalse();
    }
}
