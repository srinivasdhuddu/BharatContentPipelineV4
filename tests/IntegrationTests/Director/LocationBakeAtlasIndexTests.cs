// BCOS-D8 — LocationBakeAtlasIndex facts.
//
// Locks:
//   1. Canonical text format is exact and stable across runs.
//   2. Hash hex is 64-char lowercase Blake2b-256 (deterministic).
//   3. Any-field flip → key flip (key sensitivity matrix: 5 fields).
//   4. Miss yields Outcome=Miss, Entry=null, Reason "atlas-miss:<hex>:gen-required".
//   5. Hit returns the seeded entry and Reason "atlas-hit:<hex>".
//   6. Store-contract violation (entry whose own key hashes differently)
//      yields Miss with explicit "store-contract-violation:<hex>" reason
//      — never silently trusts a mismatched entry.
//   7. Lookup is deterministic (same input → byte-identical verdict).
//   8. Null args throw ArgumentNullException.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class LocationBakeAtlasIndexTests
{
    private const string Ns = "VL.cog.dir.asset.location";
    private static readonly DateTimeOffset BakeUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static LocationAtlasKey Key(
        string loc = "chennai-marina",
        string model = "sdxl-1.0",
        long seed = 42,
        LocationAngle angle = LocationAngle.E,
        LocationDaypart day = LocationDaypart.Day) =>
        new(loc, model, seed, angle, day);

    private static LocationAtlasEntry Entry(LocationAtlasKey k) =>
        new(k,
            Mp4Path:       $"/baked/{k.LocationId}/{k.Angle}-{k.Daypart}.mp4",
            PosterPngPath: $"/baked/{k.LocationId}/{k.Angle}-{k.Daypart}.png",
            BakedAtUtc:    BakeUtc);

    [Fact]
    public void CanonicalText_Is_Exact()
    {
        var k = Key();
        k.CanonicalText().Should().Be("v1|chennai-marina|sdxl-1.0|42|E|Day");
    }

    [Fact]
    public void HashHex_Is_64Char_Lowercase_Hex_And_Deterministic()
    {
        var k = Key();
        var h1 = k.CanonicalHashHex();
        var h2 = k.CanonicalHashHex();
        h1.Should().Be(h2);
        h1.Length.Should().Be(64);
        h1.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Theory]
    [InlineData("chennai-marina", "sdxl-1.0",     42, LocationAngle.E,  LocationDaypart.Day)]
    [InlineData("delhi-india-gate","sdxl-1.0",    42, LocationAngle.E,  LocationDaypart.Day)] // loc flip
    [InlineData("chennai-marina", "sdxl-1.5",     42, LocationAngle.E,  LocationDaypart.Day)] // model flip
    [InlineData("chennai-marina", "sdxl-1.0",     43, LocationAngle.E,  LocationDaypart.Day)] // seed flip
    [InlineData("chennai-marina", "sdxl-1.0",     42, LocationAngle.W,  LocationDaypart.Day)] // angle flip
    [InlineData("chennai-marina", "sdxl-1.0",     42, LocationAngle.E,  LocationDaypart.Night)]// daypart flip
    public void Key_Is_Sensitive_To_Every_Field(
        string loc, string model, long seed, LocationAngle angle, LocationDaypart day)
    {
        var baseline = Key().CanonicalHashHex();
        var probe    = new LocationAtlasKey(loc, model, seed, angle, day).CanonicalHashHex();
        // First row of theory data == baseline; rest must differ.
        var equalsBaseline =
            loc == "chennai-marina" && model == "sdxl-1.0" && seed == 42
            && angle == LocationAngle.E && day == LocationDaypart.Day;
        (probe == baseline).Should().Be(equalsBaseline);
    }

    [Fact]
    public void Miss_Yields_Miss_Reason_And_NullEntry()
    {
        var store = new InMemoryAtlasStore();
        var k = Key();
        var v = LocationBakeAtlasIndex.Lookup(k, store);
        v.Outcome.Should().Be(AtlasLookupOutcome.Miss);
        v.Entry.Should().BeNull();
        v.KeyHashHex.Should().Be(k.CanonicalHashHex());
        v.Reason.Should().Be($"{Ns}|atlas-miss:{k.CanonicalHashHex()}:gen-required");
    }

    [Fact]
    public void Hit_Returns_SeededEntry_And_HitReason()
    {
        var k = Key();
        var seeded = Entry(k);
        var store = new InMemoryAtlasStore(new[] { seeded });
        var v = LocationBakeAtlasIndex.Lookup(k, store);
        v.Outcome.Should().Be(AtlasLookupOutcome.Hit);
        v.Entry.Should().Be(seeded);
        v.Reason.Should().Be($"{Ns}|atlas-hit:{k.CanonicalHashHex()}");
    }

    [Fact]
    public void StoreContractViolation_Refuses_Loudly_AsMiss_NotSilentHit()
    {
        // Pathological store: returns an entry whose Key does NOT hash to the
        // requested key hex. The index must refuse, never silently trust it.
        var requested = Key();
        var imposter  = Entry(Key(loc: "wrong-location")); // different hash
        var store = new MismatchedStore(
            requestedHex: requested.CanonicalHashHex(),
            returnEntry:  imposter);
        var v = LocationBakeAtlasIndex.Lookup(requested, store);
        v.Outcome.Should().Be(AtlasLookupOutcome.Miss);
        v.Entry.Should().BeNull();
        v.Reason.Should().StartWith($"{Ns}|atlas-miss:{requested.CanonicalHashHex()}:store-contract-violation:");
    }

    [Fact]
    public void Lookup_Is_Deterministic()
    {
        var k = Key();
        var store = new InMemoryAtlasStore(new[] { Entry(k) });
        var a = LocationBakeAtlasIndex.Lookup(k, store);
        var b = LocationBakeAtlasIndex.Lookup(k, store);
        a.Should().Be(b);
    }

    [Fact]
    public void Null_Args_Throw()
    {
        var store = new InMemoryAtlasStore();
        var k = Key();
        ((Action)(() => LocationBakeAtlasIndex.Lookup(null!, store))).Should().Throw<ArgumentNullException>();
        ((Action)(() => LocationBakeAtlasIndex.Lookup(k, null!))).Should().Throw<ArgumentNullException>();
    }

    // Test-only store that always returns the same (intentionally mismatched) entry.
    private sealed class MismatchedStore : IAtlasStore
    {
        private readonly string _requestedHex;
        private readonly LocationAtlasEntry _entry;
        public MismatchedStore(string requestedHex, LocationAtlasEntry returnEntry)
        {
            _requestedHex = requestedHex;
            _entry        = returnEntry;
        }
        public LocationAtlasEntry? TryGet(string keyHashHex)
            => keyHashHex == _requestedHex ? _entry : null;
    }
}
