// Bharat Master P0e — Pillar Field · EmotionalFieldSolver tests.
//
// Pure-static, no I/O. Reason-trace ns "cinema.field.emotion".
// Signing tests use the charter fixture triple (D=2753, E=17, N=3233).
// Fixed UTC fixture per charter rule #10: 2026-05-04T12:00:00Z.

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Field;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0e")]
public sealed class EmotionalFieldSolverTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    // Charter rule #9 RSA fixture triple.
    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    [Fact]
    public void FieldAxis_Order_Is_Stable()
    {
        Assert.Equal(0, (int)FieldAxis.Fear);
        Assert.Equal(1, (int)FieldAxis.Hope);
        Assert.Equal(2, (int)FieldAxis.Tension);
        Assert.Equal(3, (int)FieldAxis.Grief);
        Assert.Equal(4, (int)FieldAxis.Wonder);
        Assert.Equal(5, (int)FieldAxis.Joy);
        Assert.Equal(6, (int)FieldAxis.Anger);
        Assert.Equal(7, (int)FieldAxis.Calm);
        Assert.Equal(8, EmotionalFieldSolver.ChannelCount);
    }

    [Fact]
    public void Empty_Field_Has_Zero_Channels_On_Every_Cell()
    {
        var field = EmotionalFieldSolver.Empty(FixedUtc, 5, decay: 0.1, propagation: 0.2);
        Assert.Equal(5, field.Cells.Length);
        foreach (var cell in field.Cells)
        {
            Assert.Equal(8, cell.Channels.Length);
            Assert.All(cell.Channels, v => Assert.Equal(0.0, v));
        }
    }

    [Fact]
    public void Empty_Clamps_Propagation_To_Half()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 3, decay: 0.0, propagation: 0.9);
        Assert.Equal(0.5, f.Propagation);
    }

    [Fact]
    public void ApplyImpulses_Hits_Target_Cell_Channel()
    {
        var field = EmotionalFieldSolver.Empty(FixedUtc, 4, decay: 0.0, propagation: 0.0);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0002", FieldAxis.Fear, 0.8, "cinema.field.test/fear"));
        var (next, reason) = EmotionalFieldSolver.ApplyImpulses(field, imps);
        Assert.Equal(0.8, EmotionalFieldSolver.Read(next, "0002", FieldAxis.Fear));
        Assert.Equal(0.0, EmotionalFieldSolver.Read(next, "0002", FieldAxis.Hope));
        Assert.Equal(0.0, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Fear));
        Assert.StartsWith("cinema.field.emotion", reason);
        Assert.Contains("hits=1", reason);
        Assert.Contains("misses=0", reason);
    }

    [Fact]
    public void ApplyImpulses_Clamps_Above_One()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 1, 0.0, 0.0);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0000", FieldAxis.Grief, 1.5, "cinema.field.test"));
        var (next, _) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        Assert.Equal(1.0, EmotionalFieldSolver.Read(next, "0000", FieldAxis.Grief));
    }

    [Fact]
    public void ApplyImpulses_Misses_Unknown_Cells()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 2, 0.0, 0.0);
        var imps = ImmutableArray.Create(
            new FieldImpulse("nope", FieldAxis.Joy, 1.0, "cinema.field.test"));
        var (_, reason) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        Assert.Contains("misses=1", reason);
    }

    [Fact]
    public void Propagate_Spreads_To_Neighbours_On_Ring()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 4, decay: 0.0, propagation: 0.25);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0001", FieldAxis.Tension, 1.0, "cinema.field.test"));
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        var (next, reason) = EmotionalFieldSolver.Propagate(seeded);

        // With p=0.25, decay=0: self*1.0 = 0.5, neighbours each get 0.25.
        Assert.Equal(0.50, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Tension), 10);
        Assert.Equal(0.25, EmotionalFieldSolver.Read(next, "0000", FieldAxis.Tension), 10);
        Assert.Equal(0.25, EmotionalFieldSolver.Read(next, "0002", FieldAxis.Tension), 10);
        Assert.Equal(0.00, EmotionalFieldSolver.Read(next, "0003", FieldAxis.Tension), 10);
        Assert.StartsWith("cinema.field.emotion", reason);
    }

    [Fact]
    public void Propagate_Ring_Wraps_Last_To_First()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 3, decay: 0.0, propagation: 0.25);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0000", FieldAxis.Anger, 1.0, "cinema.field.test"));
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        var (next, _) = EmotionalFieldSolver.Propagate(seeded);
        // Ring of 3: cell 0's neighbours are 2 and 1; both should get 0.25.
        Assert.Equal(0.25, EmotionalFieldSolver.Read(next, "0002", FieldAxis.Anger), 10);
        Assert.Equal(0.25, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Anger), 10);
    }

    [Fact]
    public void Propagate_Decay_Reduces_Magnitude()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 4, decay: 0.5, propagation: 0.0);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0001", FieldAxis.Hope, 0.8, "cinema.field.test"));
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        var (next, _) = EmotionalFieldSolver.Propagate(seeded);
        // decay=0.5, p=0 => v' = 0.5 * v = 0.4
        Assert.Equal(0.4, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Hope), 10);
    }

    [Fact]
    public void CanonicalJson_Is_Byte_Equal_Across_Runs()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 3, decay: 0.1, propagation: 0.2);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0001", FieldAxis.Wonder, 0.5, "cinema.field.test"));
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        var a = EmotionalFieldSolver.CanonicalJson(seeded);
        var b = EmotionalFieldSolver.CanonicalJson(seeded);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Blake2bHex_Is_Stable_For_Fixed_Input()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 3, decay: 0.1, propagation: 0.2);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0001", FieldAxis.Wonder, 0.5, "cinema.field.test"));
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        var h1 = EmotionalFieldSolver.Blake2bHex(seeded);
        var h2 = EmotionalFieldSolver.Blake2bHex(seeded);
        Assert.Equal(h1, h2);
        Assert.Equal(64, h1.Length); // 32-byte digest hex
    }

    [Fact]
    public void Sign_Verify_Roundtrip_With_Fixture_Triple()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 2, decay: 0.05, propagation: 0.15);
        var imps = ImmutableArray.Create(
            new FieldImpulse("0000", FieldAxis.Grief, 0.7, "cinema.field.test"));
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(f, imps);
        var sig = EmotionalFieldSolver.SignHex(seeded, new BigInteger(D), new BigInteger(N));
        Assert.True(
            EmotionalFieldSolver.VerifyHex(seeded, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void Verify_Rejects_Tampered_Field()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 2, decay: 0.05, propagation: 0.15);
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(
            f, ImmutableArray.Create(
                new FieldImpulse("0000", FieldAxis.Joy, 0.4, "cinema.field.test")));
        var sig = EmotionalFieldSolver.SignHex(seeded, new BigInteger(D), new BigInteger(N));

        var (tampered, _) = EmotionalFieldSolver.ApplyImpulses(
            seeded, ImmutableArray.Create(
                new FieldImpulse("0001", FieldAxis.Anger, 0.1, "cinema.field.test/tamper")));
        Assert.False(
            EmotionalFieldSolver.VerifyHex(
                tampered, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void Read_Unknown_Cell_Returns_Zero()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 2, 0.0, 0.0);
        Assert.Equal(0.0, EmotionalFieldSolver.Read(f, "nope", FieldAxis.Fear));
    }

    [Fact]
    public void Empty_Field_Propagate_Is_Noop_With_Reason()
    {
        var f = EmotionalFieldSolver.Empty(FixedUtc, 0, 0.5, 0.25);
        var (next, reason) = EmotionalFieldSolver.Propagate(f);
        Assert.Equal(0, next.Cells.Length);
        Assert.Contains("propagate.empty", reason);
    }
}
