// Bharat Cinema OS - Epic H3 cross-beat demo. Wires H1
// WorldMemoryLedger + H2 NarrativeEnergySimulator + G2 MEI
// across a 5-beat T7 Krishna-Arjuna sequence. Asserts the
// system's three cross-beat properties end-to-end:
//   (1) ledger chain signs+verifies across all 5 beats
//   (2) MEI env hash genuinely reacts to ledger growth
//       (worldMemoryHash flows from real ledger head, not a
//       free 64-hex parameter)
//   (3) NES emits emergent beat proposals at high-pressure
//       beats and stays silent (namespaced throw) at low-
//       pressure beats; the entire pipeline is byte-stable
//       on replay; same current tensor with different prior
//       history yields a different NES proposal (cross-beat
//       memory really influences the future).

using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cmr.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Nes.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.CrossBeat;

[Trait("Phase", "Real-CrossBeat-H3-Demo")]
public sealed class CrossBeatDemoTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";

    // T7 Krishna-Arjuna five-beat shape: dialog -> doubt -> grief
    // -> revelation -> climactic confrontation. Tensors escalate so
    // late beats clear the NES 0.75 emergence threshold.
    private static readonly (string Beat, double Tension, double Divinity, double Grief, double Intimacy,
        double Awe, double Fear, double Hope, double War)[] Sequence =
    {
        ("ka-b1-dialog",       0.20, 0.30, 0.10, 0.50, 0.20, 0.10, 0.40, 0.10),
        ("ka-b2-doubt",        0.45, 0.40, 0.30, 0.35, 0.30, 0.30, 0.30, 0.30),
        ("ka-b3-grief",        0.60, 0.50, 0.70, 0.25, 0.45, 0.55, 0.20, 0.40),
        ("ka-b4-revelation",   0.55, 1.00, 0.30, 0.40, 1.00, 0.30, 0.90, 0.30),
        ("ka-b5-confrontation",1.00, 0.60, 0.30, 0.20, 0.60, 0.80, 0.50, 1.00),
    };

    private sealed record BeatArtifacts(
        EnsEmotionalTensor Tensor,
        CmrResidueReceipt Residue,
        WorldMemoryLedgerReceipt LedgerAfter,
        MeiEnvironmentReceipt Environment,
        EmergentBeatProposalReceipt? Proposal);

    private static CinemaOsRequest SignedRequest(
        StoryCategory story = StoryCategory.T7KrishnaArjunaMythology,
        NativityLane nativity = NativityLane.N13Sanskrit)
    {
        var draft = CinemaOsRequestSigner.Assemble(
            "job_h3", story, nativity,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D,
            seed: 7, utcIso: FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    private static EnsEmotionalTensor SignedTensor(
        string beatId, double tension, double divinity, double grief, double intimacy,
        double awe, double fear, double hope, double war)
    {
        var draft = EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, war);
        return EnsEmotionalTensorSigner.Sign(draft, D, E, N);
    }

    private static UpcPerformancePlanReceipt SignedPlanForTensor(EnsEmotionalTensor tensor, NativityLane lane)
    {
        // Plan only needs to be hash-coupled to the tensor for MEI's
        // contract; fill hashes with deterministic stable strings.
        var draft = UpcPerformancePlanSigner.Assemble(
            storyNodeId: "node-" + tensor.BeatId,
            nativityLane: lane.ToString(),
            embodimentId: "krishna-arjuna",
            tensor: tensor,
            rigCurvesHashBlake2b: new string('a', 64),
            cameraPathHashBlake2b: new string('b', 64),
            environmentHashBlake2b: new string('c', 64),
            bgmStemsHashBlake2b: new string('d', 64),
            vfxCuesHashBlake2b: new string('e', 64),
            lipsyncCurvesHashBlake2b: new string('f', 64));
        return UpcPerformancePlanSigner.Sign(draft, D, E, N);
    }

    /// <summary>
    /// Runs the five-beat T7 sequence end-to-end. For each beat:
    /// 1. sign ENS tensor; 2. sign CMR residue from tensor;
    /// 3. append residue to signed ledger; 4. derive+sign MEI
    /// environment using ledger.HeadEntryHash as worldMemoryHash
    /// (real cross-beat memory, not free hex); 5. attempt
    /// NES.Propose - capture if it clears threshold, null
    /// otherwise (below-threshold is a namespaced throw, swallowed
    /// only here at the demo seam where absence is informational).
    /// </summary>
    private static List<BeatArtifacts> RunSequence(CinemaOsRequest request)
    {
        var ledger = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var storyTag = request.StoryCategory.ToString();
        var nativityTag = request.NativityLane.ToString();
        var artifacts = new List<BeatArtifacts>(Sequence.Length);

        foreach (var b in Sequence)
        {
            var tensor = SignedTensor(b.Beat, b.Tension, b.Divinity, b.Grief,
                b.Intimacy, b.Awe, b.Fear, b.Hope, b.War);

            var residueDraft = CmrResidueSigner.Assemble(tensor, storyTag, nativityTag);
            var residue = CmrResidueSigner.Sign(residueDraft, D, E, N);

            var appendedUnsigned = WorldMemoryLedgerSigner.Append(request, ledger, residue);
            ledger = WorldMemoryLedgerSigner.Sign(appendedUnsigned, D, E, N);

            var plan = SignedPlanForTensor(tensor, request.NativityLane);
            var envDraft = MeiEnvironmentDeriver.Derive(request, tensor, plan, ledger.HeadEntryHash);
            var env = MeiEnvironmentSigner.Sign(envDraft, D, E, N);

            EmergentBeatProposalReceipt? proposal = null;
            try
            {
                var pUnsigned = NarrativeEnergySimulator.Propose(request, tensor, ledger);
                proposal = NarrativeEnergySimulator.Sign(pUnsigned, D, E, N);
            }
            catch (System.InvalidOperationException ex)
                when (ex.Message.StartsWith("cinema.nes.beat|pressure-below-threshold"))
            {
                proposal = null;
            }

            artifacts.Add(new BeatArtifacts(tensor, residue, ledger, env, proposal));
        }

        return artifacts;
    }

    [Fact]
    public void Five_beat_sequence_chains_ledger_drives_mei_emits_nes_proposals()
    {
        var request = SignedRequest();
        var run = RunSequence(request);

        run.Should().HaveCount(5);
        var finalLedger = run[^1].LedgerAfter;
        WorldMemoryLedgerSigner.Verify(finalLedger, E, N).Should().BeTrue();
        finalLedger.Entries.Should().HaveCount(5);

        // Each MEI environment hash must be unique: env genuinely
        // reacts to ledger growth, not to free hex.
        var envHashes = new HashSet<string>();
        foreach (var a in run)
            envHashes.Add(a.Environment.EnvironmentHashBlake2b).Should().BeTrue(
                "MEI env should differ as ledger head advances");

        // Late beats (b4 revelation, b5 confrontation) must emit
        // emergent proposals; b1 dialog must not (it is structurally
        // low pressure - the "absence is named" guarantee).
        run[0].Proposal.Should().BeNull("dialog beat is below NES threshold");
        run[^1].Proposal.Should().NotBeNull("climactic beat must emerge");
        run.FindAll(a => a.Proposal is not null).Count.Should().BeGreaterThanOrEqualTo(2);

        // Every signed proposal verifies and is hash-coupled to the
        // ledger head visible at its beat.
        foreach (var a in run)
        {
            if (a.Proposal is null) continue;
            NarrativeEnergySimulator.Verify(a.Proposal, E, N).Should().BeTrue();
            a.Proposal.SourceLedgerHashBlake2b.Should().Be(a.LedgerAfter.LedgerHashBlake2b);
            a.Proposal.SourceTensorHashBlake2b.Should().Be(a.Tensor.TensorHashBlake2b);
        }
    }

    [Fact]
    public void Demo_replay_is_byte_identical_across_whole_sequence()
    {
        var request = SignedRequest();
        var a = RunSequence(request);
        var b = RunSequence(request);

        a.Should().HaveCount(b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            a[i].LedgerAfter.LedgerHashBlake2b.Should().Be(b[i].LedgerAfter.LedgerHashBlake2b);
            a[i].LedgerAfter.HeadEntryHash.Should().Be(b[i].LedgerAfter.HeadEntryHash);
            a[i].Environment.EnvironmentHashBlake2b.Should().Be(b[i].Environment.EnvironmentHashBlake2b);
            (a[i].Proposal?.ProposalHashBlake2b ?? "").Should().Be(b[i].Proposal?.ProposalHashBlake2b ?? "");
            (a[i].Proposal?.SignatureHex ?? "").Should().Be(b[i].Proposal?.SignatureHex ?? "");
        }
    }

    [Fact]
    public void Same_climactic_tensor_with_different_prior_history_yields_different_proposal()
    {
        var request = SignedRequest();

        // Path A: full 5-beat run.
        var runA = RunSequence(request);
        var climaxA = runA[^1].Proposal!;

        // Path B: skip beat 4 (revelation). b1, b2, b3, b5 only.
        // Different prior history => different ledger head visible
        // at climax, even though the climax tensor is byte-identical.
        var ledger = WorldMemoryLedgerSigner.Sign(
            WorldMemoryLedgerSigner.Empty(request), D, E, N);
        var storyTag = request.StoryCategory.ToString();
        var nativityTag = request.NativityLane.ToString();

        foreach (var idx in new[] { 0, 1, 2, 4 })
        {
            var b = Sequence[idx];
            var t = SignedTensor(b.Beat, b.Tension, b.Divinity, b.Grief, b.Intimacy,
                b.Awe, b.Fear, b.Hope, b.War);
            var residueDraft = CmrResidueSigner.Assemble(t, storyTag, nativityTag);
            var residue = CmrResidueSigner.Sign(residueDraft, D, E, N);
            ledger = WorldMemoryLedgerSigner.Sign(
                WorldMemoryLedgerSigner.Append(request, ledger, residue), D, E, N);
        }
        var b5 = Sequence[4];
        var climaxTensor = SignedTensor(b5.Beat, b5.Tension, b5.Divinity, b5.Grief,
            b5.Intimacy, b5.Awe, b5.Fear, b5.Hope, b5.War);
        var climaxB = NarrativeEnergySimulator.Sign(
            NarrativeEnergySimulator.Propose(request, climaxTensor, ledger), D, E, N);

        // Same tensor on climactic beat, but A saw doubt+grief+
        // revelation in between. B did not. Ledger heads differ ->
        // proposal hashes differ -> cross-beat memory truly drives
        // the future.
        climaxA.SourceTensorHashBlake2b.Should().Be(climaxB.SourceTensorHashBlake2b);
        climaxA.SourceLedgerHashBlake2b.Should().NotBe(climaxB.SourceLedgerHashBlake2b);
        climaxA.ProposalHashBlake2b.Should().NotBe(climaxB.ProposalHashBlake2b);
    }

    [Fact]
    public void Tampering_a_middle_beat_residue_breaks_full_ledger_verification()
    {
        var request = SignedRequest();
        var run = RunSequence(request);
        var finalLedger = run[^1].LedgerAfter;
        WorldMemoryLedgerSigner.Verify(finalLedger, E, N).Should().BeTrue();

        // Tamper entry 2's ResidueHashBlake2b (beat-3 grief). Chain
        // hash recomputation must fail because the entry hash no
        // longer matches the signature.
        var entries = finalLedger.Entries.ToArray();
        entries[2] = entries[2] with { ResidueHashBlake2b = new string('0', 64) };
        var tampered = finalLedger with { Entries = entries };

        WorldMemoryLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
