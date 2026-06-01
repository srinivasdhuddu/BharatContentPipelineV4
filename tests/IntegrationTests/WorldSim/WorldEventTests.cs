// E14.W3 — Discrete event v1 (KAN-264).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.WorldSim.V1.Event;
using Xunit;

namespace IntegrationTests.WorldSim;

[Trait("Phase", "Real-World-W3")]
public sealed class WorldEventTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static WorldEvent SignedEv(int atTick = 3, long delta = 100_000L, string id = "ev0") =>
        WorldEventSigner.Sign(
            WorldEventSigner.Assemble("r", id, atTick, "encounter", "e0", delta, "DEADBEEF"),
            D, E, N);

    [Fact]
    public void Signed_Event_Verifies()
    {
        var ev = SignedEv();
        WorldEventSigner.Verify(ev, E, N).Should().BeTrue();
        ev.Schema.Should().Be(WorldEvent.SchemaTag);
    }

    [Fact]
    public void Refuses_Run_Id_Empty()
    {
        Action a = () => WorldEventSigner.Assemble("", "e", 0, "k", "t", 0, "p");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.event|run-id-empty");
    }

    [Fact]
    public void Refuses_Event_Id_Empty()
    {
        Action a = () => WorldEventSigner.Assemble("r", "", 0, "k", "t", 0, "p");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.event|event-id-empty");
    }

    [Fact]
    public void Refuses_Kind_Empty()
    {
        Action a = () => WorldEventSigner.Assemble("r", "e", 0, "", "t", 0, "p");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.event|kind-empty");
    }

    [Fact]
    public void Refuses_Target_Empty()
    {
        Action a = () => WorldEventSigner.Assemble("r", "e", 0, "k", "", 0, "p");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.event|target-entity-id-empty");
    }

    [Fact]
    public void Refuses_At_Tick_Negative()
    {
        Action a = () => WorldEventSigner.Assemble("r", "e", -1, "k", "t", 0, "p");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.event|at-tick-negative");
    }

    [Fact]
    public void Refuses_Payload_Hash_Empty()
    {
        Action a = () => WorldEventSigner.Assemble("r", "e", 0, "k", "t", 0, "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.world.sim.event|payload-hash-empty");
    }

    [Fact]
    public void Different_Mood_Delta_Different_Hash()
    {
        SignedEv(delta: 100).ReceiptHashBlake2b.Should().NotBe(SignedEv(delta: 200).ReceiptHashBlake2b);
    }

    [Fact]
    public void Tamper_At_Tick_Breaks_Verify()
    {
        var ev = SignedEv();
        WorldEventSigner.Verify(ev with { AtTick = ev.AtTick + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Mood_Delta_Breaks_Verify()
    {
        var ev = SignedEv();
        WorldEventSigner.Verify(ev with { MoodDeltaMicro = ev.MoodDeltaMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Event_Verify_False()
    {
        var ev = SignedEv();
        WorldEventSigner.Verify(ev with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
