// E44 — Real Performance Runtime + Lipsync (fixture-first).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Rpr.V1;
using Xunit;

namespace IntegrationTests.Rpr;

[Trait("Phase", "Real-Rpr-E44")]
public sealed class RprPerformanceTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static RprPerformanceReceipt Signed(int frames = 24, string shot = "shot-001", string emb = "emb-hero")
    {
        var fs = RprFixtureRuntime.Render(shot, emb, frames);
        return RprPerformanceSigner.Sign(
            RprPerformanceSigner.Assemble(shot, emb, framesPerSecond: 24, backendKind: RprPerformanceReceipt.BackendFixture, fs),
            D, E, N);
    }

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        RprPerformanceSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(RprPerformanceReceipt.SchemaTag);
        r.FrameCount.Should().Be(24);
        r.BackendKind.Should().Be(RprPerformanceReceipt.BackendFixture);
    }

    [Fact]
    public void Determinism_Same_Inputs_Same_Receipt()
    {
        var a = Signed();
        var b = Signed();
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameMerkleHashBlake2b.Should().Be(b.FrameMerkleHashBlake2b);
        a.LipsyncCurveAggregateHashBlake2b.Should().Be(b.LipsyncCurveAggregateHashBlake2b);
    }

    [Fact]
    public void Different_Shot_Different_Merkle()
    {
        var a = Signed(shot: "shot-A");
        var b = Signed(shot: "shot-B");
        a.FrameMerkleHashBlake2b.Should().NotBe(b.FrameMerkleHashBlake2b);
    }

    [Fact]
    public void Different_Embodiment_Different_Merkle()
    {
        var a = Signed(emb: "emb-hero");
        var b = Signed(emb: "emb-villain");
        a.FrameMerkleHashBlake2b.Should().NotBe(b.FrameMerkleHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_ShotId()
    {
        Action a = () => RprPerformanceSigner.Assemble("", "e", 24, RprPerformanceReceipt.BackendFixture,
            RprFixtureRuntime.Render("shot", "emb", 4));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|shot-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Embodiment()
    {
        Action a = () => RprPerformanceSigner.Assemble("s", "", 24, RprPerformanceReceipt.BackendFixture,
            RprFixtureRuntime.Render("shot", "emb", 4));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|embodiment-id-empty");
    }

    [Fact]
    public void Refuses_NonPositive_Fps()
    {
        Action a = () => RprPerformanceSigner.Assemble("s", "e", 0, RprPerformanceReceipt.BackendFixture,
            RprFixtureRuntime.Render("shot", "emb", 4));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|fps-non-positive");
    }

    [Fact]
    public void Refuses_Unknown_Backend()
    {
        Action a = () => RprPerformanceSigner.Assemble("s", "e", 24, "after-effects",
            RprFixtureRuntime.Render("shot", "emb", 4));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|backend-kind-unknown");
    }

    [Fact]
    public void Refuses_Empty_Frames()
    {
        Action a = () => RprPerformanceSigner.Assemble("s", "e", 24, RprPerformanceReceipt.BackendFixture,
            ImmutableArray<RprFrame>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|frames-empty");
    }

    [Fact]
    public void Refuses_NonMonotonic_FrameIndex()
    {
        var bad = ImmutableArray.Create(new RprFrame(1, "AA", "BB"));
        Action a = () => RprPerformanceSigner.Assemble("s", "e", 24, RprPerformanceReceipt.BackendFixture, bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|frame-index-non-monotonic");
    }

    [Fact]
    public void Refuses_Empty_RigState()
    {
        var bad = ImmutableArray.Create(new RprFrame(0, "", "BB"));
        Action a = () => RprPerformanceSigner.Assemble("s", "e", 24, RprPerformanceReceipt.BackendFixture, bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|rig-state-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Lipsync()
    {
        var bad = ImmutableArray.Create(new RprFrame(0, "AA", ""));
        Action a = () => RprPerformanceSigner.Assemble("s", "e", 24, RprPerformanceReceipt.BackendFixture, bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rpr.performance|lipsync-hash-empty");
    }

    [Fact]
    public void Tamper_FrameCount_Breaks_Verify()
    {
        var r = Signed();
        RprPerformanceSigner.Verify(r with { FrameCount = r.FrameCount - 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Merkle_Breaks_Verify()
    {
        var r = Signed();
        var flipped = r.FrameMerkleHashBlake2b[0] == 'A' ? 'B' : 'A';
        var bad = r with { FrameMerkleHashBlake2b = flipped + r.FrameMerkleHashBlake2b[1..] };
        RprPerformanceSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Fixture_Render_Has_Monotonic_Frames()
    {
        var fs = RprFixtureRuntime.Render("shot", "emb", 8);
        for (var i = 0; i < fs.Length; i++)
            fs[i].FrameIndex.Should().Be(i);
    }
}
