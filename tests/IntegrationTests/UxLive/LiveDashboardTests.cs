// E28 — Living Dashboard.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.UxLive.V1;
using Xunit;

namespace IntegrationTests.UxLive;

[Trait("Phase", "Real-UxLive-E28")]
public sealed class LiveDashboardTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static LivePanelTick Tick(string panel, long epoch = 1, long tick = 7, string state = "STATE-HASH")
        => LivePanelTickSigner.Sign(LivePanelTickSigner.Assemble(panel, epoch, tick, state), D, E, N);

    private static ImmutableArray<LivePanelTick> FourPanels() => ImmutableArray.Create(
        Tick(LiveDashboardSnapshot.PanelWorldSim),
        Tick(LiveDashboardSnapshot.PanelTaste),
        Tick(LiveDashboardSnapshot.PanelMusic),
        Tick(LiveDashboardSnapshot.PanelTwinScoring));

    [Fact]
    public void Snapshot_Verifies()
    {
        var s = LiveDashboardSnapshotSigner.Sign(LiveDashboardSnapshotSigner.Assemble("dash-1", 1_000_000L, FourPanels()), D, E, N);
        LiveDashboardSnapshotSigner.Verify(s, E, N).Should().BeTrue();
        s.Panels.Length.Should().Be(4);
        s.Schema.Should().Be(LiveDashboardSnapshot.SchemaTag);
    }

    [Fact]
    public void Each_Panel_Verifies()
    {
        foreach (var p in FourPanels()) LivePanelTickSigner.Verify(p, E, N).Should().BeTrue();
    }

    [Fact]
    public void Determinism()
    {
        var a = LiveDashboardSnapshotSigner.Sign(LiveDashboardSnapshotSigner.Assemble("d", 100L, FourPanels()), D, E, N);
        var b = LiveDashboardSnapshotSigner.Sign(LiveDashboardSnapshotSigner.Assemble("d", 100L, FourPanels()), D, E, N);
        a.SnapshotHashBlake2b.Should().Be(b.SnapshotHashBlake2b);
        a.PanelsMerkleHashBlake2b.Should().Be(b.PanelsMerkleHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Dashboard_Id()
    {
        Action a = () => LiveDashboardSnapshotSigner.Assemble("", 1L, FourPanels());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.snapshot|dashboard-id-empty");
    }

    [Fact]
    public void Refuses_Non_Positive_Snapshot_At()
    {
        Action a = () => LiveDashboardSnapshotSigner.Assemble("d", 0L, FourPanels());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.snapshot|snapshot-at-non-positive");
    }

    [Fact]
    public void Refuses_Empty_Panels()
    {
        Action a = () => LiveDashboardSnapshotSigner.Assemble("d", 1L, ImmutableArray<LivePanelTick>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.snapshot|panels-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Panel()
    {
        var b = FourPanels().ToBuilder();
        b[2] = b[2] with { TickHashBlake2b = "", SignatureHex = "" };
        Action a = () => LiveDashboardSnapshotSigner.Assemble("d", 1L, b.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.snapshot|panel-unsigned");
    }

    [Fact]
    public void Refuses_Duplicate_Panel_Tag()
    {
        var dup = ImmutableArray.Create(Tick("world-sim"), Tick("world-sim"));
        Action a = () => LiveDashboardSnapshotSigner.Assemble("d", 1L, dup);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.snapshot|panel-tag-duplicate");
    }

    [Fact]
    public void Tick_Refuses_Empty_Panel_Tag()
    {
        Action a = () => LivePanelTickSigner.Assemble("", 0, 0, "STATE");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.tick|panel-tag-empty");
    }

    [Fact]
    public void Tick_Refuses_Negative_Epoch()
    {
        Action a = () => LivePanelTickSigner.Assemble("p", -1, 0, "STATE");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.tick|panel-epoch-negative");
    }

    [Fact]
    public void Tick_Refuses_Empty_State_Hash()
    {
        Action a = () => LivePanelTickSigner.Assemble("p", 0, 0, "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.live.tick|panel-state-hash-empty");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var s = LiveDashboardSnapshotSigner.Sign(LiveDashboardSnapshotSigner.Assemble("d", 1L, FourPanels()), D, E, N);
        LiveDashboardSnapshotSigner.Verify(s with { DashboardId = "alien" }, E, N).Should().BeFalse();
    }
}
