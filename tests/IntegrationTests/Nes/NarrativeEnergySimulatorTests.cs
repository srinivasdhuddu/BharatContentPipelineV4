// Bharat Cinema OS - Epic H2 tests. NarrativeEnergySimulator.
// Retires D8 (beats authored, not emergent) by proving:
// - Propose(request, tensor, ledger) emits a signed receipt only
//   when accumulated pressure clears the emergence threshold,
//   throwing namespaced reasons otherwise.
// - Archetype is a deterministic argmax over four axes.
// - Receipt is replay-byte-identical and bound to BOTH tensor
//   hash and ledger hash (changing either flips the proposal).

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cmr.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Nes.V1;
using Xunit;

namespace IntegrationTests.Nes;

[Trait("Phase", "Real-Nes-H2-EmergentBeat")]
public sealed class NarrativeEnergySimulatorTests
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
            "job_h2", story, nativity,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D,
            seed: 7, utcIso: FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    private static EnsEmotionalTensor SignedTensor(
        string beatId,
        double tension, double divinity, double grief, double intimacy,
        double awe, double fear, double hope, double war)
    {
        var draft = EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, war);
        return EnsEmotionalTensorSigner.Sign(draft, D, E, N);
    }

    private static WorldMemoryLedgerReceipt SignedLedger(CinemaOsRequest request, int entries)
    {
        var unsigned = WorldMemoryLedgerSigner.Empty(request);
        var ledger = WorldMemoryLedgerSigner.Sign(unsigned, D, E, N);
        for (int i = 0; i < entries; i++)
        {
            var t = SignedTensor($"beat-{i}", 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
            var residueDraft = CmrResidueSigner.Assemble(t, request.StoryCategory.ToString(), request.NativityLane.ToString());
            var residue = CmrResidueSigner.Sign(residueDraft, D, E, N);
            var appendedUnsigned = WorldMemoryLedgerSigner.Append(request, ledger, residue);
            ledger = WorldMemoryLedgerSigner.Sign(appendedUnsigned, D, E, N);
        }
        return ledger;
    }

    [Fact]
    public void Pressure_above_threshold_signs_and_verifies()
    {
        var request = SignedRequest();
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledger = SignedLedger(request, 0);

        var unsigned = NarrativeEnergySimulator.Propose(request, tensor, ledger);
        var signed = NarrativeEnergySimulator.Sign(unsigned, D, E, N);

        NarrativeEnergySimulator.Verify(signed, E, N).Should().BeTrue();
        signed.Schema.Should().Be(EmergentBeatProposalReceipt.SchemaTag);
        signed.StoryAxisTag.Should().Be("T7KrishnaArjunaMythology");
        signed.NativityAxisTag.Should().Be("N13Sanskrit");
        signed.ProposedBeatId.Should().StartWith("beat-main|emergent|");
        signed.Pressure.Should().BeGreaterThanOrEqualTo(EmergentBeatProposalReceipt.EmergenceThreshold);
        signed.Intensity.Should().Be(signed.Pressure);
        signed.SourceTensorHashBlake2b.Should().Be(tensor.TensorHashBlake2b);
        signed.SourceLedgerHashBlake2b.Should().Be(ledger.LedgerHashBlake2b);
        signed.CounterfactualReason.Should().StartWith("cinema.nes.beat|archetype=");
        signed.CounterfactualReason.Should().Contain("if-runner-up-had-won-archetype-would-be=");
    }

    [Fact]
    public void Pressure_below_threshold_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor("beat-flat", 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
        var ledger = SignedLedger(request, 0);

        var act = () => NarrativeEnergySimulator.Propose(request, tensor, ledger);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.nes.beat|pressure-below-threshold*");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var request = SignedRequest();
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledger = SignedLedger(request, 0);

        var a = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledger), D, E, N);
        var b = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledger), D, E, N);

        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.DeltaTension.Should().Be(b.DeltaTension);
        a.DeltaDivinity.Should().Be(b.DeltaDivinity);
        a.DeltaGrief.Should().Be(b.DeltaGrief);
        a.DeltaHope.Should().Be(b.DeltaHope);
    }

    [Fact]
    public void Different_ledger_changes_proposal_hash()
    {
        var request = SignedRequest();
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledgerA = SignedLedger(request, 0);
        var ledgerB = SignedLedger(request, 3);

        var a = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledgerA), D, E, N);
        var b = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledgerB), D, E, N);

        a.SourceLedgerHashBlake2b.Should().NotBe(b.SourceLedgerHashBlake2b);
        a.ProposalHashBlake2b.Should().NotBe(b.ProposalHashBlake2b);
    }

    [Fact]
    public void Different_tensor_changes_proposal_hash()
    {
        var request = SignedRequest();
        var ledger = SignedLedger(request, 0);
        var tensorA = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var tensorB = SignedTensor("beat-main", 0.9, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);

        var a = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensorA, ledger), D, E, N);
        var b = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensorB, ledger), D, E, N);

        a.SourceTensorHashBlake2b.Should().NotBe(b.SourceTensorHashBlake2b);
        a.ProposalHashBlake2b.Should().NotBe(b.ProposalHashBlake2b);
    }

    [Fact]
    public void Archetype_confrontation_wins_on_tension_war_dominance()
    {
        var request = SignedRequest();
        // All-saturated tensor: scoreConf = 1+1+0.5 = 2.5 dominates
        // scoreStill=2.0, scoreThresh=2.0, scoreDrift=0.75.
        var tensor = SignedTensor("beat-conf", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledger = SignedLedger(request, 0);

        var signed = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledger), D, E, N);
        signed.Archetype.Should().Be(EmergentBeatArchetype.Confrontation);
        signed.ProposedBeatId.Should().EndWith("|Confrontation");
    }

    [Fact]
    public void Archetype_stillness_wins_on_divinity_intimacy_dominance()
    {
        var request = SignedRequest();
        // Div+Int=2.0 dominates; Conf small (Fear=1 only -> 0.5);
        // boost ledger to reach threshold.
        var tensor = SignedTensor("beat-still",
            tension: 0.0, divinity: 1.0, grief: 0.0, intimacy: 1.0,
            awe: 1.0, fear: 1.0, hope: 0.0, war: 0.0);
        var ledger = SignedLedger(request, 7);

        var signed = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledger), D, E, N);
        signed.Archetype.Should().Be(EmergentBeatArchetype.Stillness);
        signed.ProposedBeatId.Should().EndWith("|Stillness");
    }

    [Fact]
    public void Archetype_threshold_wins_on_hope_awe_dominance()
    {
        var request = SignedRequest();
        // Hope+Awe=2.0 dominates; Conf=0; Still=0; Drift=0-1+0+0.5=-0.5.
        var tensor = SignedTensor("beat-thresh",
            tension: 0.0, divinity: 0.0, grief: 0.0, intimacy: 0.0,
            awe: 1.0, fear: 0.0, hope: 1.0, war: 0.0);
        var ledger = SignedLedger(request, 10);

        var signed = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledger), D, E, N);
        signed.Archetype.Should().Be(EmergentBeatArchetype.Threshold);
        signed.ProposedBeatId.Should().EndWith("|Threshold");
    }

    [Fact]
    public void Archetype_drift_wins_on_grief_minus_hope_dominance()
    {
        var request = SignedRequest();
        // Drift = grief-hope+fear*0.25+0.5 = 1-0+0.25+0.5 = 1.75.
        // Conf = 0+0+0.5 = 0.5. Still=0+0.5=0.5. Thresh=0+0=0.
        var tensor = SignedTensor("beat-drift",
            tension: 0.0, divinity: 0.0, grief: 1.0, intimacy: 0.5,
            awe: 0.0, fear: 1.0, hope: 0.0, war: 0.0);
        var ledger = SignedLedger(request, 10);

        var signed = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledger), D, E, N);
        signed.Archetype.Should().Be(EmergentBeatArchetype.Drift);
        signed.ProposedBeatId.Should().EndWith("|Drift");
    }

    [Fact]
    public void Hash_tamper_breaks_verification()
    {
        var request = SignedRequest();
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledger = SignedLedger(request, 0);
        var signed = NarrativeEnergySimulator.Sign(NarrativeEnergySimulator.Propose(request, tensor, ledger), D, E, N);

        var tampered = signed with { Archetype = EmergentBeatArchetype.Drift };

        NarrativeEnergySimulator.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var request = SignedRequest() with { SignatureHex = "" };
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledger = SignedLedger(SignedRequest(), 0);

        var act = () => NarrativeEnergySimulator.Propose(request, tensor, ledger);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.nes.beat|request-unsigned");
    }

    [Fact]
    public void Unsigned_tensor_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0)
            with { SignatureHex = "" };
        var ledger = SignedLedger(request, 0);

        var act = () => NarrativeEnergySimulator.Propose(request, tensor, ledger);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.nes.beat|tensor-unsigned");
    }

    [Fact]
    public void Unsigned_ledger_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledger = SignedLedger(request, 0) with { SignatureHex = "" };

        var act = () => NarrativeEnergySimulator.Propose(request, tensor, ledger);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.nes.beat|ledger-unsigned");
    }

    [Fact]
    public void Story_axis_mismatch_between_ledger_and_request_throws_with_namespace()
    {
        var requestA = SignedRequest(story: StoryCategory.T7KrishnaArjunaMythology);
        var requestB = SignedRequest(story: StoryCategory.T6HistoricalDocumentary);
        var tensor = SignedTensor("beat-main", 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var ledgerForB = SignedLedger(requestB, 0);

        var act = () => NarrativeEnergySimulator.Propose(requestA, tensor, ledgerForB);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.nes.beat|story-axis-mismatch");
    }
}
