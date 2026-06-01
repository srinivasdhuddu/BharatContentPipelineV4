// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) tests for
// the canonical CacheKey.Compute helper.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA.Cache;

namespace IntegrationTests.CinemaOSDev.TierA.Cache;

[Trait("Phase", "Dev-D5")]
public sealed class CacheKeyTests
{
    private const string Version = "test.v1";

    private static MeaningBundle Bundle(
        string trace = "T0",
        string field = "F0",
        string symbol = "S0",
        string world = "W0",
        string tensor = "G0",
        string beat = "B0",
        string music = "M0") => new(
            TraceId: new KernelTraceId(trace),
            FieldHashHex: field.PadRight(64, 'X'),
            SymbolHashHex: symbol.PadRight(64, 'X'),
            WorldTickHashHex: world.PadRight(64, 'X'),
            TensorHashHex: tensor.PadRight(64, 'X'),
            BeatHashHex: beat.PadRight(64, 'X'),
            MusicHashHex: music.PadRight(64, 'X'),
            Reason: "test.bundle");

    private static AssetSlice Asset(string trace = "T0", string hash = "A0") => new(
        TraceId: new KernelTraceId(trace),
        ResolvedAssetPaths: ImmutableArray<string>.Empty,
        ResolutionReasons: ImmutableArray<string>.Empty,
        ResolutionTraceHashHex: hash.PadRight(64, 'X'),
        Reason: "test.asset");

    [Fact]
    public void Compute_Same_Inputs_Yield_Same_Key()
    {
        var k1 = CacheKey.Compute(Bundle(), Asset(), "seed-A", Version);
        var k2 = CacheKey.Compute(Bundle(), Asset(), "seed-A", Version);
        Assert.Equal(k1, k2);
    }

    [Fact]
    public void Compute_Returns_64_Hex_Char_Key()
    {
        var k = CacheKey.Compute(Bundle(), Asset(), "seed-A", Version);
        Assert.Equal(64, k.Length);
        foreach (var c in k)
        {
            Assert.True(Uri.IsHexDigit(c), $"non-hex char: {c}");
        }
    }

    [Fact]
    public void Compute_Different_Seed_Different_Key()
    {
        var k1 = CacheKey.Compute(Bundle(), Asset(), "seed-A", Version);
        var k2 = CacheKey.Compute(Bundle(), Asset(), "seed-B", Version);
        Assert.NotEqual(k1, k2);
    }

    [Fact]
    public void Compute_Different_FieldHash_Different_Key()
    {
        var k1 = CacheKey.Compute(Bundle(field: "F1"), Asset(), "seed-A", Version);
        var k2 = CacheKey.Compute(Bundle(field: "F2"), Asset(), "seed-A", Version);
        Assert.NotEqual(k1, k2);
    }

    [Fact]
    public void Compute_Different_AssetHash_Different_Key()
    {
        var k1 = CacheKey.Compute(Bundle(), Asset(hash: "A1"), "seed-A", Version);
        var k2 = CacheKey.Compute(Bundle(), Asset(hash: "A2"), "seed-A", Version);
        Assert.NotEqual(k1, k2);
    }

    [Fact]
    public void Compute_Different_ProducerVersion_Different_Key()
    {
        var k1 = CacheKey.Compute(Bundle(), Asset(), "seed-A", "v1");
        var k2 = CacheKey.Compute(Bundle(), Asset(), "seed-A", "v2");
        Assert.NotEqual(k1, k2);
    }

    [Theory]
    [InlineData("BeatHashHex")]
    [InlineData("TensorHashHex")]
    [InlineData("MusicHashHex")]
    [InlineData("SymbolHashHex")]
    [InlineData("WorldTickHashHex")]
    public void Compute_Each_Bundle_Hash_Participates(string which)
    {
        var baseline = CacheKey.Compute(Bundle(), Asset(), "seed-A", Version);
        var mutated = which switch
        {
            "BeatHashHex" => CacheKey.Compute(Bundle(beat: "BX"), Asset(), "seed-A", Version),
            "TensorHashHex" => CacheKey.Compute(Bundle(tensor: "GX"), Asset(), "seed-A", Version),
            "MusicHashHex" => CacheKey.Compute(Bundle(music: "MX"), Asset(), "seed-A", Version),
            "SymbolHashHex" => CacheKey.Compute(Bundle(symbol: "SX"), Asset(), "seed-A", Version),
            "WorldTickHashHex" => CacheKey.Compute(Bundle(world: "WX"), Asset(), "seed-A", Version),
            _ => throw new ArgumentException(which),
        };
        Assert.NotEqual(baseline, mutated);
    }

    [Fact]
    public void Compute_Null_Inputs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CacheKey.Compute(null!, Asset(), "s", Version));
        Assert.Throws<ArgumentNullException>(() =>
            CacheKey.Compute(Bundle(), null!, "s", Version));
        Assert.Throws<ArgumentNullException>(() =>
            CacheKey.Compute(Bundle(), Asset(), null!, Version));
        Assert.Throws<ArgumentNullException>(() =>
            CacheKey.Compute(Bundle(), Asset(), "s", null!));
    }
}
