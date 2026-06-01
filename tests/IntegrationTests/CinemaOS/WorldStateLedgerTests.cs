// Bharat Master P0c — Pillar Pcr · WorldStateLedger tests.
//
// Pure-static, no I/O. Reason-trace ns "cinema.pcr.world_state".
// Signing tests use the charter fixture triple (D=2753, E=17, N=3233)
// that RecipeSigner already round-trips.

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Pcr;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0c")]
public sealed class WorldStateLedgerTests
{
    // Charter rule #10 fixture: fixed UTC 2026-05-04T12:00:00Z.
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    // Charter rule #9 RSA fixture triple.
    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    private static Mutation M(string target, string kind, float mag) =>
        new(target, kind, mag, $"cinema.pcr.test/{target}={kind}@{mag:F2}");

    private static WorldStateTransition T(
        string sceneId, string prior, string next, params Mutation[] muts) =>
        new(sceneId, FixedUtc, muts.ToImmutableArray(), prior, next,
            $"cinema.pcr.world_state.test/{sceneId}");

    [Fact]
    public void Append_To_Default_Array_Yields_Single_Entry()
    {
        var ledger = default(ImmutableArray<WorldStateTransition>);
        var next = WorldStateLedger.Append(ledger, T("S04", "GENESIS", "SHA-A"));
        Assert.Equal(1, next.Length);
        Assert.Equal("S04", next[0].SceneId);
    }

    [Fact]
    public void Append_Is_Pure_Original_Array_Unchanged()
    {
        var ledger = ImmutableArray.Create(T("S01", "GENESIS", "SHA-A"));
        var next = WorldStateLedger.Append(ledger, T("S02", "SHA-A", "SHA-B"));
        Assert.Equal(1, ledger.Length);
        Assert.Equal(2, next.Length);
    }

    [Fact]
    public void ResolveLatest_Empty_Returns_Genesis()
    {
        var ledger = ImmutableArray<WorldStateTransition>.Empty;
        var (sha, reason) = WorldStateLedger.ResolveLatest(ledger, "GENESIS");
        Assert.Equal("GENESIS", sha);
        Assert.StartsWith("cinema.pcr.world_state", reason);
    }

    [Fact]
    public void ResolveLatest_Walks_Chain_In_Order()
    {
        var ledger = ImmutableArray.Create(
            T("S01", "GENESIS", "SHA-A", M("village/wall_n", "Damage", 0.30f)),
            T("S04", "SHA-A",   "SHA-B", M("village/wall_n", "Damage", 0.70f)),
            T("S07", "SHA-B",   "SHA-C", M("village/wall_n", "Damage", 1.00f)));
        var (sha, _) = WorldStateLedger.ResolveLatest(ledger, "GENESIS");
        Assert.Equal("SHA-C", sha);
    }

    [Fact]
    public void ResolveLatest_Detects_Broken_Chain()
    {
        var ledger = ImmutableArray.Create(
            T("S01", "GENESIS",   "SHA-A"),
            T("S02", "SHA-WRONG", "SHA-B"));
        var (sha, reason) = WorldStateLedger.ResolveLatest(ledger, "GENESIS");
        Assert.Null(sha);
        Assert.Contains("broken_chain", reason);
        Assert.Contains("idx=1", reason);
    }

    [Fact]
    public void CanonicalJson_Is_Deterministic_Byte_Equal_Across_Runs()
    {
        var ledger = ImmutableArray.Create(
            T("S01", "GENESIS", "SHA-A",
                M("village/wall_n", "Damage", 0.30f),
                M("props/banner.east", "Knockdown", 1.00f)));
        var b1 = WorldStateLedger.CanonicalJson(ledger);
        var b2 = WorldStateLedger.CanonicalJson(ledger);
        Assert.Equal(b1, b2);
    }

    [Fact]
    public void Blake2bHex_Is_Stable_For_Same_Ledger()
    {
        var ledger = ImmutableArray.Create(
            T("S01", "GENESIS", "SHA-A"),
            T("S02", "SHA-A",   "SHA-B"));
        var h1 = WorldStateLedger.Blake2bHex(ledger);
        var h2 = WorldStateLedger.Blake2bHex(ledger);
        Assert.Equal(h1, h2);
        Assert.Equal(64, h1.Length); // 32 bytes hex
    }

    [Fact]
    public void Different_Ledgers_Yield_Different_Blake2b_Hashes()
    {
        var a = ImmutableArray.Create(T("S01", "GENESIS", "SHA-A"));
        var b = ImmutableArray.Create(T("S01", "GENESIS", "SHA-B"));
        Assert.NotEqual(
            WorldStateLedger.Blake2bHex(a),
            WorldStateLedger.Blake2bHex(b));
    }

    [Fact]
    public void Sign_And_Verify_Round_Trip_With_Fixture_Triple()
    {
        var ledger = ImmutableArray.Create(
            T("S04", "GENESIS", "SHA-A",
                M("village/wall_n", "Damage", 0.50f)));
        var sig = WorldStateLedger.SignHex(
            ledger, new BigInteger(D), new BigInteger(N));
        Assert.NotEmpty(sig);
        var ok = WorldStateLedger.VerifyHex(
            ledger, sig, new BigInteger(E), new BigInteger(N));
        Assert.True(ok,
            "cinema.pcr.world_state.test signature failed to verify");
    }

    [Fact]
    public void Verify_Fails_When_Ledger_Mutated_After_Sign()
    {
        var ledger = ImmutableArray.Create(T("S01", "GENESIS", "SHA-A"));
        var sig = WorldStateLedger.SignHex(
            ledger, new BigInteger(D), new BigInteger(N));
        var tampered = ledger.Add(T("S02", "SHA-X", "SHA-Y"));
        var ok = WorldStateLedger.VerifyHex(
            tampered, sig, new BigInteger(E), new BigInteger(N));
        Assert.False(ok,
            "cinema.pcr.world_state.test tampered ledger must NOT verify");
    }

    [Fact]
    public void Records_Are_Sealed_PrimaryCtor_Only()
    {
        // Charter rule #6: sealed records, primary-ctor only, no body
        // validators in record positional ctors.
        Assert.True(typeof(Mutation).IsSealed,
            "cinema.pcr.world_state.test Mutation must be sealed");
        Assert.True(typeof(WorldStateTransition).IsSealed,
            "cinema.pcr.world_state.test WorldStateTransition must be sealed");
    }
}
