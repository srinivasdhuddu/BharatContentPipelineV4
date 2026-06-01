// Bharat Master P0g — Pillar World tests · Memory Gravity + Reality Tick.
//
// Pure-static, no I/O. Ns "cinema.world.gravity" / "cinema.world.tick".
// Fixed UTC fixture per charter rule #10. Sign/verify uses charter
// fixture triple (D=2753, E=17, N=3233).

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Field;
using CinemaOS.Pcr;
using CinemaOS.Symbol;
using CinemaOS.World;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0g")]
public sealed class WorldTickTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    private static EmotionalField BlankField(int cells = 4) =>
        EmotionalFieldSolver.Empty(FixedUtc, cells, decay: 0.0, propagation: 0.0);

    private static EmotionalField SeededField(string cellId, FieldAxis axis, double v)
    {
        var f = BlankField();
        var (next, _) = EmotionalFieldSolver.ApplyImpulses(
            f,
            ImmutableArray.Create(
                new FieldImpulse(cellId, axis, v, "cinema.field.test")));
        return next;
    }

    // -------------------- MemoryGravityMap --------------------

    [Fact]
    public void Empty_Map_Has_No_Nodes()
    {
        var g = MemoryGravityMap.Empty();
        Assert.True(g.Nodes.IsEmpty);
    }

    [Fact]
    public void Deposit_Adds_Node_With_Channel_Sum()
    {
        var f = SeededField("0001", FieldAxis.Grief, 0.6);
        var (g, reason) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "props/empty_chair",
            f, "0001", contribution: 1.0, sceneId: "S01");
        var node = MemoryGravityMap.Lookup(g, "props/empty_chair");
        Assert.NotNull(node);
        // Channel sum is 0.6 (only Grief seeded), contribution 1.0 → weight 0.6.
        Assert.Equal(0.6, node!.Weight, 10);
        Assert.Equal(FieldAxis.Grief, node.DominantAxis);
        Assert.Equal("S01", node.LastSceneId);
        Assert.Contains("dominant=Grief", reason);
    }

    [Fact]
    public void Deposit_Accumulates_On_Existing_Node()
    {
        var f = SeededField("0001", FieldAxis.Grief, 0.4);
        var (g1, _) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "props/empty_chair",
            f, "0001", 1.0, "S01");
        var (g2, _) = MemoryGravityMap.Deposit(
            g1, "props/empty_chair", f, "0001", 1.0, "S02");
        var node = MemoryGravityMap.Lookup(g2, "props/empty_chair")!;
        Assert.Equal(0.8, node.Weight, 10);
        Assert.Equal("S02", node.LastSceneId);
    }

    [Fact]
    public void Deposit_Clamps_To_MaxWeight()
    {
        var f = SeededField("0001", FieldAxis.Fear, 1.0);
        // Pump way over MaxWeight via 20 deposits of full-channel field.
        var g = MemoryGravityMap.Empty();
        for (var i = 0; i < 20; i++)
        {
            (g, _) = MemoryGravityMap.Deposit(g, "room/corridor", f, "0001", 1.0, "S01");
        }
        var node = MemoryGravityMap.Lookup(g, "room/corridor")!;
        Assert.Equal(MemoryGravityMap.MaxWeight, node.Weight, 10);
    }

    [Fact]
    public void Deposit_Contribution_Negative_Clamps_To_Zero()
    {
        var f = SeededField("0001", FieldAxis.Joy, 0.5);
        var (g, _) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "room/garden",
            f, "0001", contribution: -1.0, sceneId: "S01");
        // Node exists (we entered the deposit branch) but weight is 0.
        var node = MemoryGravityMap.Lookup(g, "room/garden")!;
        Assert.Equal(0.0, node.Weight, 10);
    }

    [Fact]
    public void Deposit_Missing_Cell_Is_No_Op_With_Miss_Reason()
    {
        var f = SeededField("0000", FieldAxis.Joy, 0.5);
        var (g, reason) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "room/garden",
            f, "ZZZZ", 1.0, "S01");
        Assert.True(g.Nodes.IsEmpty);
        Assert.Contains("miss.cell=ZZZZ", reason);
    }

    [Fact]
    public void Decay_Reduces_All_Weights_Without_Removing_Nodes()
    {
        var f = SeededField("0001", FieldAxis.Grief, 0.8);
        var (g, _) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "props/empty_chair", f, "0001", 1.0, "S01");
        var (decayed, _) = MemoryGravityMap.Decay(g, decay: 0.5);
        var node = MemoryGravityMap.Lookup(decayed, "props/empty_chair")!;
        Assert.Equal(0.4, node.Weight, 10);
        Assert.Single(decayed.Nodes);
    }

    [Fact]
    public void CanonicalJson_Is_Byte_Equal_Across_Runs()
    {
        var f = SeededField("0001", FieldAxis.Wonder, 0.3);
        var (g, _) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "room/sunset_bench", f, "0001", 1.0, "S01");
        Assert.Equal(MemoryGravityMap.CanonicalJson(g), MemoryGravityMap.CanonicalJson(g));
    }

    [Fact]
    public void Gravity_Sign_Verify_Roundtrip()
    {
        var f = SeededField("0001", FieldAxis.Grief, 0.5);
        var (g, _) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "props/empty_chair", f, "0001", 1.0, "S01");
        var sig = MemoryGravityMap.SignHex(g, new BigInteger(D), new BigInteger(N));
        Assert.True(MemoryGravityMap.VerifyHex(
            g, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void Gravity_Verify_Rejects_Tampered_Map()
    {
        var f = SeededField("0001", FieldAxis.Grief, 0.5);
        var (g, _) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "props/empty_chair", f, "0001", 1.0, "S01");
        var sig = MemoryGravityMap.SignHex(g, new BigInteger(D), new BigInteger(N));
        var (tampered, _) = MemoryGravityMap.Deposit(
            g, "room/elsewhere", f, "0001", 1.0, "S02");
        Assert.False(MemoryGravityMap.VerifyHex(
            tampered, sig, new BigInteger(E), new BigInteger(N)));
    }

    // -------------------- WorldTick (Reality Tick) --------------------

    private static WorldTickInput BasicInput(string sceneId)
    {
        var field = BlankField();
        return new WorldTickInput(
            SceneId: sceneId,
            Timestamp: FixedUtc,
            Field: field,
            SymbolTags: ImmutableArray.Create(
                new SymbolTag("0001", SymbolToken.Rain, 1.0, "cinema.symbol.test")),
            GravityBindings: ImmutableArray.Create(
                ("props/empty_chair", "0001")),
            PriorGravity: MemoryGravityMap.Empty(),
            PriorLedger: ImmutableArray<WorldStateTransition>.Empty,
            PriorStateAssetSha: "sha-genesis",
            NewStateAssetSha: "sha-" + sceneId,
            Mutations: ImmutableArray<Mutation>.Empty);
    }

    [Fact]
    public void Advance_Projects_Symbol_Propagates_Deposits_And_Appends()
    {
        var output = WorldTick.Advance(BasicInput("S01"));

        // Symbol tag Rain projected Grief +0.30 on cell 0001 before propagate.
        // Propagation has decay 0, p 0, so the value survives unchanged.
        Assert.Equal(0.30, EmotionalFieldSolver.Read(output.Field, "0001", FieldAxis.Grief), 10);

        // Gravity node created.
        var node = MemoryGravityMap.Lookup(output.Gravity, "props/empty_chair");
        Assert.NotNull(node);
        // Channel sum after Rain = 0.30 (Grief) + 0.10 (Hope) + 0.05 (Fear)
        //                       + 0.05 (Tension) + 0.05 (Wonder) + 0.10 (Calm) = 0.65.
        // Deposit contribution 0.25 → 0.1625. Decay 0.05 → *0.95 = 0.154375.
        Assert.Equal(0.154375, node!.Weight, 6);

        // Ledger gained one transition.
        Assert.Single(output.Ledger);
        Assert.Contains("ledger.len=1", output.Reason);
        Assert.Contains("grav.hits=1", output.Reason);
    }

    [Fact]
    public void Advance_Is_Deterministic_Byte_Equal_Across_Calls()
    {
        var a = WorldTick.Advance(BasicInput("S01"));
        var b = WorldTick.Advance(BasicInput("S01"));
        Assert.Equal(WorldTick.CanonicalJson(a), WorldTick.CanonicalJson(b));
        Assert.Equal(WorldTick.Blake2bHex(a), WorldTick.Blake2bHex(b));
    }

    [Fact]
    public void Advance_Different_Scenes_Yield_Different_Hashes()
    {
        var a = WorldTick.Advance(BasicInput("S01"));
        var b = WorldTick.Advance(BasicInput("S02"));
        Assert.NotEqual(WorldTick.Blake2bHex(a), WorldTick.Blake2bHex(b));
    }

    [Fact]
    public void Advance_With_Missing_Binding_Cell_Counts_As_Miss()
    {
        var input = BasicInput("S01") with
        {
            GravityBindings = ImmutableArray.Create(("props/empty_chair", "ZZZZ")),
        };
        var output = WorldTick.Advance(input);
        Assert.Contains("grav.hits=0", output.Reason);
        Assert.Contains("miss=1", output.Reason);
        Assert.True(output.Gravity.Nodes.IsEmpty);
    }

    [Fact]
    public void Advance_Chains_Across_Multiple_Ticks()
    {
        var first = WorldTick.Advance(BasicInput("S01"));
        var secondInput = new WorldTickInput(
            SceneId: "S02",
            Timestamp: FixedUtc.AddSeconds(1),
            Field: first.Field,
            SymbolTags: ImmutableArray.Create(
                new SymbolTag("0001", SymbolToken.EmptyChair, 1.0, "cinema.symbol.test")),
            GravityBindings: ImmutableArray.Create(
                ("props/empty_chair", "0001")),
            PriorGravity: first.Gravity,
            PriorLedger: first.Ledger,
            PriorStateAssetSha: "sha-S01",
            NewStateAssetSha: "sha-S02",
            Mutations: ImmutableArray<Mutation>.Empty);
        var second = WorldTick.Advance(secondInput);

        Assert.Equal(2, second.Ledger.Length);
        var node = MemoryGravityMap.Lookup(second.Gravity, "props/empty_chair")!;
        // Two deposits on the same node — weight strictly greater than after one tick.
        Assert.True(node.Weight > 0.154375);

        // World-state ledger chain stays valid.
        var (tip, reason) = WorldStateLedger.ResolveLatest(second.Ledger, "sha-genesis");
        Assert.Equal("sha-S02", tip);
        Assert.Contains("resolved", reason);
    }

    [Fact]
    public void Advance_Output_Sign_Verify_Roundtrip()
    {
        var output = WorldTick.Advance(BasicInput("S01"));
        var sig = WorldTick.SignHex(output, new BigInteger(D), new BigInteger(N));
        Assert.True(WorldTick.VerifyHex(output, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void Advance_Verify_Rejects_Tampered_Output()
    {
        var output = WorldTick.Advance(BasicInput("S01"));
        var sig = WorldTick.SignHex(output, new BigInteger(D), new BigInteger(N));
        var tampered = output with { Reason = output.Reason + "/tamper" };
        Assert.False(WorldTick.VerifyHex(
            tampered, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void Advance_Reason_Echoes_Ns()
    {
        var output = WorldTick.Advance(BasicInput("S01"));
        Assert.StartsWith("cinema.world.tick.", output.Reason);
        Assert.Contains("cinema.symbol", output.Reason);
        Assert.Contains("cinema.field.emotion", output.Reason);
        Assert.Contains("cinema.world.gravity", output.Reason);
    }
}
