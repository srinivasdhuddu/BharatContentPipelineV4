// Bharat Master P0f — Pillar Symbol · SymbolLexicon tests.
//
// Pure-static, no I/O. Reason-trace ns "cinema.symbol".
// Signing tests use the charter fixture triple (D=2753, E=17, N=3233).
// Fixed UTC fixture per charter rule #10: 2026-05-04T12:00:00Z.

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Field;
using CinemaOS.Symbol;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0f")]
public sealed class SymbolLexiconTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    private static EmotionalField BlankField(int cells = 4) =>
        EmotionalFieldSolver.Empty(FixedUtc, cells, decay: 0.0, propagation: 0.0);

    [Fact]
    public void SymbolToken_Order_Is_Stable()
    {
        Assert.Equal(0, (int)SymbolToken.None);
        Assert.Equal(1, (int)SymbolToken.Rain);
        Assert.Equal(2, (int)SymbolToken.Mirror);
        Assert.Equal(3, (int)SymbolToken.Fog);
        Assert.Equal(4, (int)SymbolToken.Corridor);
        Assert.Equal(5, (int)SymbolToken.Sunset);
        Assert.Equal(6, (int)SymbolToken.Dust);
        Assert.Equal(7, (int)SymbolToken.Threshold);
        Assert.Equal(8, (int)SymbolToken.EmptyChair);
    }

    [Fact]
    public void Seed_Lexicon_Has_All_Tokens_In_Order()
    {
        Assert.Equal(9, SymbolLexicon.Seed.Length);
        for (var i = 0; i < SymbolLexicon.Seed.Length; i++)
        {
            Assert.Equal((SymbolToken)i, SymbolLexicon.Seed[i].Token);
            Assert.Equal(
                EmotionalFieldSolver.ChannelCount,
                SymbolLexicon.Seed[i].FieldAxisModifiers.Length);
        }
    }

    [Fact]
    public void None_Sentinel_Has_Zero_Modifiers()
    {
        var m = SymbolLexicon.Lookup(SymbolToken.None);
        Assert.All(m.FieldAxisModifiers, v => Assert.Equal(0.0, v));
        Assert.Equal(0.0, m.MoodIntensity);
        Assert.Equal("motif.none", m.LeitmotifMotifId);
    }

    [Fact]
    public void Lookup_Returns_None_For_Out_Of_Range()
    {
        var m = SymbolLexicon.Lookup((SymbolToken)9999);
        Assert.Equal(SymbolToken.None, m.Token);
    }

    [Fact]
    public void Apply_None_Tag_Is_Noop()
    {
        var f = BlankField();
        var tags = ImmutableArray.Create(
            new SymbolTag("0000", SymbolToken.None, 1.0, "cinema.symbol.test"));
        var (next, reason) = SymbolLexicon.Apply(f, tags);
        foreach (var cell in next.Cells)
        {
            Assert.All(cell.Channels, v => Assert.Equal(0.0, v));
        }
        Assert.StartsWith("cinema.symbol", reason);
    }

    [Fact]
    public void Apply_Rain_Lifts_Grief_Channel()
    {
        var f = BlankField();
        var tags = ImmutableArray.Create(
            new SymbolTag("0001", SymbolToken.Rain, 1.0, "cinema.symbol.test"));
        var (next, reason) = SymbolLexicon.Apply(f, tags);
        // Rain seed: Grief +0.30 at weight 1.0
        Assert.Equal(0.30, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Grief), 10);
        // Joy is -0.20 but field starts at 0 so clamps at 0.
        Assert.Equal(0.00, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Joy), 10);
        Assert.Contains("hits=1", reason);
        Assert.Contains("misses=0", reason);
    }

    [Fact]
    public void Apply_Corridor_Lifts_Fear_And_Tension()
    {
        var f = BlankField();
        var tags = ImmutableArray.Create(
            new SymbolTag("0000", SymbolToken.Corridor, 1.0, "cinema.symbol.test"));
        var (next, _) = SymbolLexicon.Apply(f, tags);
        Assert.Equal(0.30, EmotionalFieldSolver.Read(next, "0000", FieldAxis.Fear), 10);
        Assert.Equal(0.35, EmotionalFieldSolver.Read(next, "0000", FieldAxis.Tension), 10);
    }

    [Fact]
    public void Apply_Weight_Half_Halves_Delta()
    {
        var f = BlankField();
        var tags = ImmutableArray.Create(
            new SymbolTag("0002", SymbolToken.Sunset, 0.5, "cinema.symbol.test"));
        var (next, _) = SymbolLexicon.Apply(f, tags);
        // Sunset Wonder +0.25 at weight 0.5 = +0.125
        Assert.Equal(0.125, EmotionalFieldSolver.Read(next, "0002", FieldAxis.Wonder), 10);
    }

    [Fact]
    public void Apply_Clamps_Negative_Channels_To_Zero()
    {
        // Seed Joy at 0.05, then Rain (-0.20) on the same cell.
        var f = BlankField();
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(
            f,
            ImmutableArray.Create(
                new FieldImpulse("0001", FieldAxis.Joy, 0.05, "cinema.field.test")));
        var (next, _) = SymbolLexicon.Apply(
            seeded,
            ImmutableArray.Create(
                new SymbolTag("0001", SymbolToken.Rain, 1.0, "cinema.symbol.test")));
        Assert.Equal(0.0, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Joy), 10);
    }

    [Fact]
    public void Apply_Clamps_Above_One()
    {
        // Pre-seed Grief at 0.85, then Rain (+0.30) — should clamp at 1.0.
        var f = BlankField();
        var (seeded, _) = EmotionalFieldSolver.ApplyImpulses(
            f,
            ImmutableArray.Create(
                new FieldImpulse("0001", FieldAxis.Grief, 0.85, "cinema.field.test")));
        var (next, _) = SymbolLexicon.Apply(
            seeded,
            ImmutableArray.Create(
                new SymbolTag("0001", SymbolToken.Rain, 1.0, "cinema.symbol.test")));
        Assert.Equal(1.0, EmotionalFieldSolver.Read(next, "0001", FieldAxis.Grief), 10);
    }

    [Fact]
    public void Apply_Missing_Cells_Are_Counted_As_Misses()
    {
        var f = BlankField(2);
        var tags = ImmutableArray.Create(
            new SymbolTag("0001", SymbolToken.Fog, 1.0, "cinema.symbol.test"),
            new SymbolTag("nope", SymbolToken.Fog, 1.0, "cinema.symbol.test"));
        var (_, reason) = SymbolLexicon.Apply(f, tags);
        Assert.Contains("hits=1", reason);
        Assert.Contains("misses=1", reason);
    }

    [Fact]
    public void Apply_Empty_Tag_List_Returns_Same_Field_Shape()
    {
        var f = BlankField(3);
        var (next, reason) = SymbolLexicon.Apply(
            f, ImmutableArray<SymbolTag>.Empty);
        Assert.Equal(3, next.Cells.Length);
        Assert.Contains("apply.none", reason);
    }

    [Fact]
    public void Apply_Weight_Negative_Clamps_To_Zero_Weight()
    {
        // Negative weight should behave like 0 — no field change.
        var f = BlankField();
        var tags = ImmutableArray.Create(
            new SymbolTag("0000", SymbolToken.Corridor, -0.5, "cinema.symbol.test"));
        var (next, _) = SymbolLexicon.Apply(f, tags);
        Assert.Equal(0.0, EmotionalFieldSolver.Read(next, "0000", FieldAxis.Fear), 10);
    }

    [Fact]
    public void CanonicalJson_Is_Byte_Equal_Across_Runs()
    {
        var tags = ImmutableArray.Create(
            new SymbolTag("0001", SymbolToken.Mirror, 0.6, "cinema.symbol.test"),
            new SymbolTag("0003", SymbolToken.Dust, 0.4, "cinema.symbol.test"));
        var a = SymbolLexicon.CanonicalJson(tags);
        var b = SymbolLexicon.CanonicalJson(tags);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Sign_Verify_Roundtrip_With_Fixture_Triple()
    {
        var tags = ImmutableArray.Create(
            new SymbolTag("0000", SymbolToken.Threshold, 0.7, "cinema.symbol.test"),
            new SymbolTag("0002", SymbolToken.EmptyChair, 0.9, "cinema.symbol.test"));
        var sig = SymbolLexicon.SignHex(tags, new BigInteger(D), new BigInteger(N));
        Assert.True(
            SymbolLexicon.VerifyHex(tags, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void Verify_Rejects_Tampered_Tags()
    {
        var tags = ImmutableArray.Create(
            new SymbolTag("0000", SymbolToken.Threshold, 0.7, "cinema.symbol.test"));
        var sig = SymbolLexicon.SignHex(tags, new BigInteger(D), new BigInteger(N));
        var tampered = tags.Add(
            new SymbolTag("0001", SymbolToken.Dust, 0.1, "cinema.symbol.test/tamper"));
        Assert.False(
            SymbolLexicon.VerifyHex(tampered, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void SeedDigestHex_Is_Stable_And_64_Hex_Chars()
    {
        var d1 = SymbolLexicon.SeedDigestHex();
        var d2 = SymbolLexicon.SeedDigestHex();
        Assert.Equal(d1, d2);
        Assert.Equal(64, d1.Length);
    }
}
