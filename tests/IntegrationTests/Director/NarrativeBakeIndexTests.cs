// BCOS-D12 — NarrativeBakeIndex facts (≥8).
//
// Locks (CIL constraints #2 + #4):
//   1. Canonical key hash is 64-hex lowercase + deterministic.
//   2. Any key field flip (seed, weightsHash, scriptHash) flips the hash.
//   3. Miss verdict on empty store; NaN score; Ns-prefixed reason.
//   4. Hit verdict after Store; score equals stored; reason has "hit:<key>".
//   5. Store twice returns "already-present" on second call.
//   6. Frozen scope → Outcome=FrozenScope + Score=NaN + Ns "frozen-scope:<key>:<reason>".
//   7. Frozen scope on Store also refuses (no write, Outcome=FrozenScope, NaN).
//   8. Replay byte-equal: same key+store → identical verdict KeyHashHex+Reason.
//   9. Null args throw.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class NarrativeBakeIndexTests
{
    private static readonly DateTimeOffset T = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static NarrativeBakeKey CleanKey() => new(
        Seed: 42L,
        ModelVersionWeightsHash: "sdxl-1.0@deadbeefcafebabe",
        ScriptCanonicalHashBlake2b: "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789");

    [Fact]
    public void CanonicalHash_Is64HexLowercase_Deterministic()
    {
        var k = CleanKey();
        var a = k.CanonicalHashHex();
        var b = k.CanonicalHashHex();
        a.Should().Be(b);
        a.Length.Should().Be(64);
        a.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void AnyKeyField_Flip_FlipsHash()
    {
        var baseHash = CleanKey().CanonicalHashHex();
        (CleanKey() with { Seed = 43 }).CanonicalHashHex()
            .Should().NotBe(baseHash);
        (CleanKey() with { ModelVersionWeightsHash = "sdxl-1.0@x" }).CanonicalHashHex()
            .Should().NotBe(baseHash);
        (CleanKey() with { ScriptCanonicalHashBlake2b = new string('0', 64) }).CanonicalHashHex()
            .Should().NotBe(baseHash);
    }

    [Fact]
    public void Miss_OnEmptyStore_ReturnsNaN_AndNsReason()
    {
        var v = NarrativeBakeIndex.Lookup(CleanKey(),
            new InMemoryNarrativeBakeStore(), NarrativeBakeIndex.Open);

        v.Outcome.Should().Be(NarrativeBakeOutcome.Miss);
        v.Entry.Should().BeNull();
        double.IsNaN(v.Score).Should().BeTrue();
        v.Reason.Should().Be($"{NarrativeBakeIndex.Ns}|miss:{v.KeyHashHex}");
    }

    [Fact]
    public void Store_Then_Lookup_Hits_WithScore()
    {
        var key = CleanKey();
        var store = new InMemoryNarrativeBakeStore();
        var sv = NarrativeBakeIndex.Store(key, score: 0.7321,
            contentBlobPathHint: "blob/n/abcdef.bin",
            bakedAtUtc: T, store: store, budget: NarrativeBakeIndex.Open);
        sv.Reason.Should().StartWith($"{NarrativeBakeIndex.Ns}|stored:");

        var v = NarrativeBakeIndex.Lookup(key, store, NarrativeBakeIndex.Open);
        v.Outcome.Should().Be(NarrativeBakeOutcome.Hit);
        v.Score.Should().Be(0.7321);
        v.Entry.Should().NotBeNull();
        v.Entry!.ContentBlobPathHint.Should().Be("blob/n/abcdef.bin");
        v.Reason.Should().Be($"{NarrativeBakeIndex.Ns}|hit:{v.KeyHashHex}");
    }

    [Fact]
    public void Store_Twice_Returns_AlreadyPresent()
    {
        var key = CleanKey();
        var store = new InMemoryNarrativeBakeStore();
        NarrativeBakeIndex.Store(key, 0.5, "blob/x", T, store, NarrativeBakeIndex.Open);
        var v = NarrativeBakeIndex.Store(key, 0.9, "blob/y", T, store, NarrativeBakeIndex.Open);
        v.Reason.Should().StartWith($"{NarrativeBakeIndex.Ns}|already-present:");
    }

    [Fact]
    public void FrozenScope_Lookup_Refuses_WithNaN_AndFrozenReason()
    {
        var budget = new PrivacyBudget(IsFrozen: true, FrozenReason: "viewer-opt-out");
        var store  = new InMemoryNarrativeBakeStore();
        // Pre-populate so we can prove frozen short-circuits before lookup.
        NarrativeBakeIndex.Store(CleanKey(), 0.5, "blob/x", T, store, NarrativeBakeIndex.Open);

        var v = NarrativeBakeIndex.Lookup(CleanKey(), store, budget);
        v.Outcome.Should().Be(NarrativeBakeOutcome.FrozenScope);
        v.Entry.Should().BeNull();
        double.IsNaN(v.Score).Should().BeTrue();
        v.Reason.Should().Be(
            $"{NarrativeBakeIndex.Ns}|frozen-scope:{v.KeyHashHex}:viewer-opt-out");
    }

    [Fact]
    public void FrozenScope_Store_Refuses_NoWrite_NaN()
    {
        var budget = new PrivacyBudget(IsFrozen: true, FrozenReason: "policy-x");
        var store  = new InMemoryNarrativeBakeStore();

        var sv = NarrativeBakeIndex.Store(CleanKey(), 0.9, "blob/z", T, store, budget);
        sv.Outcome.Should().Be(NarrativeBakeOutcome.FrozenScope);
        double.IsNaN(sv.Score).Should().BeTrue();
        sv.Reason.Should().StartWith($"{NarrativeBakeIndex.Ns}|frozen-scope:");

        // Verify nothing was written: subsequent open-budget lookup is a miss.
        var v = NarrativeBakeIndex.Lookup(CleanKey(), store, NarrativeBakeIndex.Open);
        v.Outcome.Should().Be(NarrativeBakeOutcome.Miss);
    }

    [Fact]
    public void Replay_ByteEqual_OnSameKey_AndStore()
    {
        var key   = CleanKey();
        var store = new InMemoryNarrativeBakeStore();
        NarrativeBakeIndex.Store(key, 0.5, "blob/x", T, store, NarrativeBakeIndex.Open);

        var a = NarrativeBakeIndex.Lookup(key, store, NarrativeBakeIndex.Open);
        var b = NarrativeBakeIndex.Lookup(key, store, NarrativeBakeIndex.Open);
        a.KeyHashHex.Should().Be(b.KeyHashHex);
        a.Reason.Should().Be(b.Reason);
        a.Score.Should().Be(b.Score);
    }

    [Fact]
    public void Null_Args_Throw()
    {
        var key = CleanKey();
        var store = new InMemoryNarrativeBakeStore();
        var budget = NarrativeBakeIndex.Open;

        ((Action)(() => NarrativeBakeIndex.Lookup(null!, store, budget)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => NarrativeBakeIndex.Lookup(key, null!, budget)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => NarrativeBakeIndex.Lookup(key, store, null!)))
            .Should().Throw<ArgumentNullException>();

        ((Action)(() => NarrativeBakeIndex.Store(null!, 0.1, "x", default, store, budget)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => NarrativeBakeIndex.Store(key, 0.1, "x", default, null!, budget)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => NarrativeBakeIndex.Store(key, 0.1, "x", default, store, null!)))
            .Should().Throw<ArgumentNullException>();
    }
}
