// Bharat Cinema OS - Epic H1 tests. WorldMemoryLedgerSigner.
// Retires D7 (no cross-beat memory) by proving signed Merkle
// chain across beats: genesis, append, deterministic head,
// tamper detection, story/nativity binding, downstream MEI/ERM
// can consume HeadEntryHash as their 64-hex worldMemoryHash.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cmr.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Cmr;

[Trait("Phase", "Real-Cmr-H1-Ledger")]
public sealed class WorldMemoryLedgerSignerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";

    private static CinemaOsRequest SignedRequest(
        StoryCategory story = StoryCategory.T7KrishnaArjunaMythology,
        NativityLane nativity = NativityLane.N13Sanskrit)
    {
        var draft = CinemaOsRequestSigner.Assemble(
            "job_h1", story, nativity,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D,
            seed: 42, utcIso: FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    private static EnsEmotionalTensor SignedTensor(string beatId, double grief = 0.5)
    {
        var draft = EnsEmotionalTensorSigner.Assemble(beatId, 0.5, 0.5, grief, 0.5, 0.5, 0.5, 0.5, 0.5);
        return EnsEmotionalTensorSigner.Sign(draft, D, E, N);
    }

    private static CmrResidueReceipt SignedResidue(CinemaOsRequest request, string beatId, double grief = 0.5)
    {
        var tensor = SignedTensor(beatId, grief);
        var draft = CmrResidueSigner.Assemble(tensor, request.StoryCategory.ToString(), request.NativityLane.ToString());
        return CmrResidueSigner.Sign(draft, D, E, N);
    }

    [Fact]
    public void Genesis_ledger_signs_and_verifies()
    {
        var request = SignedRequest();
        var unsigned = WorldMemoryLedgerSigner.Empty(request);
        var ledger = WorldMemoryLedgerSigner.Sign(unsigned, D, E, N);

        WorldMemoryLedgerSigner.Verify(ledger, E, N).Should().BeTrue();
        ledger.Entries.Should().BeEmpty();
        ledger.HeadEntryHash.Should().Be(WorldMemoryLedgerReceipt.GenesisHead);
        ledger.StoryAxisTag.Should().Be("T7KrishnaArjunaMythology");
        ledger.NativityAxisTag.Should().Be("N13Sanskrit");
    }

    [Fact]
    public void Single_append_advances_head_and_verifies()
    {
        var request = SignedRequest();
        var genesis = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var residue = SignedResidue(request, "beat_001");

        var appended = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, genesis, residue), D, E, N);

        WorldMemoryLedgerSigner.Verify(appended, E, N).Should().BeTrue();
        appended.Entries.Should().HaveCount(1);
        appended.Entries[0].BeatId.Should().Be("beat_001");
        appended.Entries[0].PrevLedgerHash.Should().Be(WorldMemoryLedgerReceipt.GenesisHead);
        appended.HeadEntryHash.Should().NotBe(WorldMemoryLedgerReceipt.GenesisHead);
        appended.HeadEntryHash.Length.Should().Be(64);
    }

    [Fact]
    public void Three_beat_chain_links_correctly()
    {
        var request = SignedRequest();
        var l0 = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var l1 = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, l0, SignedResidue(request, "beat_001")), D, E, N);
        var l2 = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, l1, SignedResidue(request, "beat_002")), D, E, N);
        var l3 = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, l2, SignedResidue(request, "beat_003")), D, E, N);

        WorldMemoryLedgerSigner.Verify(l3, E, N).Should().BeTrue();
        l3.Entries.Should().HaveCount(3);
        l3.Entries[0].PrevLedgerHash.Should().Be(WorldMemoryLedgerReceipt.GenesisHead);
        l3.Entries[1].PrevLedgerHash.Should().Be(l3.Entries[0].EntryHashBlake2b);
        l3.Entries[2].PrevLedgerHash.Should().Be(l3.Entries[1].EntryHashBlake2b);
        l3.HeadEntryHash.Should().Be(l3.Entries[2].EntryHashBlake2b);
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var request = SignedRequest();
        var l0a = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var l0b = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        l0a.LedgerHashBlake2b.Should().Be(l0b.LedgerHashBlake2b);
        l0a.SignatureHex.Should().Be(l0b.SignatureHex);

        var residue = SignedResidue(request, "beat_001");
        var a = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Append(request, l0a, residue), D, E, N);
        var b = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Append(request, l0b, residue), D, E, N);
        a.LedgerHashBlake2b.Should().Be(b.LedgerHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Beat_order_matters()
    {
        var request = SignedRequest();
        var l0 = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var ab = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, l0, SignedResidue(request, "beat_a")), D, E, N);
        var abc = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, ab, SignedResidue(request, "beat_b")), D, E, N);

        var ba = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, l0, SignedResidue(request, "beat_b")), D, E, N);
        var bca = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, ba, SignedResidue(request, "beat_a")), D, E, N);

        abc.HeadEntryHash.Should().NotBe(bca.HeadEntryHash);
        abc.SignatureHex.Should().NotBe(bca.SignatureHex);
    }

    [Fact]
    public void Head_is_consumable_as_world_memory_hash_by_mei()
    {
        // Critical contract: H1's HeadEntryHash IS the 64-hex
        // worldMemoryHash MEI's deriver consumes. Closes D2's
        // remaining caveat ("worldMemoryHash arrives from H1
        // ledger" â€” now real).
        var request = SignedRequest();
        var genesis = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var l1 = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, genesis, SignedResidue(request, "beat_a")), D, E, N);

        var beatTensor = SignedTensor("beat_b", grief: 0.7);
        var draftPlan = UpcPerformancePlanSigner.Assemble(
            "node_h1", request.NativityLane.ToString(), "embodiment_krishna", beatTensor,
            new string('1', 64), new string('2', 64), new string('3', 64),
            new string('4', 64), new string('5', 64), new string('6', 64));
        var plan = UpcPerformancePlanSigner.Sign(draftPlan, D, E, N);

        // MEI must accept HeadEntryHash directly.
        var meiUnsigned = MeiEnvironmentDeriver.Derive(request, beatTensor, plan, l1.HeadEntryHash);
        var mei = MeiEnvironmentSigner.Sign(meiUnsigned, D, E, N);
        MeiEnvironmentSigner.Verify(mei, E, N).Should().BeTrue();

        // Genesis head ("0000...") must also be hex-valid (acts
        // as world-state-zero for the first beat).
        var meiGenesisU = MeiEnvironmentDeriver.Derive(request, beatTensor, plan, genesis.HeadEntryHash);
        var meiGenesis = MeiEnvironmentSigner.Sign(meiGenesisU, D, E, N);
        MeiEnvironmentSigner.Verify(meiGenesis, E, N).Should().BeTrue();

        // And the two MEI receipts must differ â€” proves world
        // memory genuinely flows into env.
        mei.SignatureHex.Should().NotBe(meiGenesis.SignatureHex);
    }

    [Fact]
    public void Entry_tamper_breaks_verification()
    {
        var request = SignedRequest();
        var l0 = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var l1 = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, l0, SignedResidue(request, "beat_a")), D, E, N);

        // Swap entry's ResidueHash for a different one without
        // recomputing chain.
        var tampered = l1 with
        {
            Entries = new[] { l1.Entries[0] with { ResidueHashBlake2b = new string('f', 64) } },
        };
        WorldMemoryLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Head_tamper_breaks_verification()
    {
        var request = SignedRequest();
        var l0 = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var l1 = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Append(request, l0, SignedResidue(request, "beat_a")), D, E, N);

        var tampered = l1 with { HeadEntryHash = new string('f', 64) };
        WorldMemoryLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var unsignedRequest = CinemaOsRequestSigner.Assemble(
            "job_h1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        var act = () => WorldMemoryLedgerSigner.Empty(unsignedRequest);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cmr.world|request-unsigned*");
    }

    [Fact]
    public void Unsigned_prev_ledger_throws_with_namespace()
    {
        var request = SignedRequest();
        var unsignedPrev = WorldMemoryLedgerSigner.Empty(request); // not signed
        var residue = SignedResidue(request, "beat_001");
        var act = () => WorldMemoryLedgerSigner.Append(request, unsignedPrev, residue);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cmr.world|prev-ledger-unsigned*");
    }

    [Fact]
    public void Story_mismatch_between_prev_and_request_throws_with_namespace()
    {
        var requestKrishna = SignedRequest(story: StoryCategory.T7KrishnaArjunaMythology);
        var requestOther = SignedRequest(story: StoryCategory.T6HistoricalDocumentary);
        var l0 = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(requestKrishna), D, E, N);
        var residue = SignedResidue(requestOther, "beat_001");
        var act = () => WorldMemoryLedgerSigner.Append(requestOther, l0, residue);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cmr.world|prev-ledger-story-mismatch*");
    }

    [Fact]
    public void Residue_story_mismatch_throws_with_namespace()
    {
        var requestKrishna = SignedRequest(story: StoryCategory.T7KrishnaArjunaMythology);
        var requestOther = SignedRequest(story: StoryCategory.T6HistoricalDocumentary);
        var l0 = WorldMemoryLedgerSigner.Sign(WorldMemoryLedgerSigner.Empty(requestKrishna), D, E, N);
        var alienResidue = SignedResidue(requestOther, "beat_001");
        var act = () => WorldMemoryLedgerSigner.Append(requestKrishna, l0, alienResidue);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cmr.world|residue-story-mismatch*");
    }
}

