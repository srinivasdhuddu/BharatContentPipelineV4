// E14.W1 — World entity + memory fragment primitives (KAN-262).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.WorldSim.V1.Entity;
using Xunit;

namespace IntegrationTests.WorldSim;

[Trait("Phase", "Real-World-W1")]
public sealed class WorldEntityTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<MemoryFragment> MemChain(int count) =>
        ImmutableArray.CreateRange(System.Linq.Enumerable.Range(0, count).Select(
            i => new MemoryFragment(i, $"AABB{i:X8}")));

    private static WorldEntity SignedEntity() =>
        WorldEntitySigner.Sign(
            WorldEntitySigner.Assemble("e-arjuna", "warrior", 25_000_000L, 600_000L, MemChain(3)),
            D, E, N);

    [Fact]
    public void Signed_Entity_Verifies()
    {
        var e = SignedEntity();
        WorldEntitySigner.Verify(e, E, N).Should().BeTrue();
        e.EntityId.Should().Be("e-arjuna");
        e.Memory.Length.Should().Be(3);
    }

    [Fact]
    public void Empty_Memory_Allowed_For_New_Entity()
    {
        var e = WorldEntitySigner.Sign(
            WorldEntitySigner.Assemble("e-new", "child", 0, 0, ImmutableArray<MemoryFragment>.Empty),
            D, E, N);
        WorldEntitySigner.Verify(e, E, N).Should().BeTrue();
    }

    [Fact]
    public void Refuses_Entity_Id_Empty()
    {
        Action a = () => WorldEntitySigner.Assemble("", "k", 0, 0, ImmutableArray<MemoryFragment>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.entity|entity-id-empty");
    }

    [Fact]
    public void Refuses_Kind_Empty()
    {
        Action a = () => WorldEntitySigner.Assemble("id", "", 0, 0, ImmutableArray<MemoryFragment>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.entity|kind-empty");
    }

    [Fact]
    public void Refuses_Age_Negative()
    {
        Action a = () => WorldEntitySigner.Assemble("id", "k", -1, 0, ImmutableArray<MemoryFragment>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.entity|age-negative");
    }

    [Fact]
    public void Refuses_Memory_Default()
    {
        Action a = () => WorldEntitySigner.Assemble("id", "k", 0, 0, default);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.entity|memory-default");
    }

    [Fact]
    public void Refuses_Memory_Index_Non_Sequential()
    {
        var bad = ImmutableArray.Create(
            new MemoryFragment(0, "ab"),
            new MemoryFragment(2, "cd"));
        Action a = () => WorldEntitySigner.Assemble("id", "k", 0, 0, bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.entity|memory-index-non-sequential");
    }

    [Fact]
    public void Refuses_Content_Hash_Empty()
    {
        var bad = ImmutableArray.Create(new MemoryFragment(0, ""));
        Action a = () => WorldEntitySigner.Assemble("id", "k", 0, 0, bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.entity|content-hash-empty");
    }

    [Fact]
    public void Tamper_Age_Breaks_Verify()
    {
        var e = SignedEntity();
        WorldEntitySigner.Verify(e with { AgeMicro = e.AgeMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Memory_Breaks_Verify()
    {
        var e = SignedEntity();
        WorldEntitySigner.Verify(
            e with { Memory = e.Memory.SetItem(0, e.Memory[0] with { ContentHashBlake2b = "XX" }) },
            E, N).Should().BeFalse();
    }

    [Fact]
    public void Default_Memory_In_Signed_Entity_Verify_Rejected()
    {
        var e = SignedEntity();
        WorldEntitySigner.Verify(e with { Memory = default }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Different_Mood_Yields_Different_Hash()
    {
        var a = WorldEntitySigner.Sign(WorldEntitySigner.Assemble("e", "k", 0, 100, ImmutableArray<MemoryFragment>.Empty), D, E, N);
        var b = WorldEntitySigner.Sign(WorldEntitySigner.Assemble("e", "k", 0, 200, ImmutableArray<MemoryFragment>.Empty), D, E, N);
        a.EntityHashBlake2b.Should().NotBe(b.EntityHashBlake2b);
    }
}
