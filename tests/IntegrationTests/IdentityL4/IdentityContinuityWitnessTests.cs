// Bharat Cinema OS - Epic L4 - Identity continuity witness tests.
//
// Charter-safe namespace + class name (no Live / E2E / LiveService
// substring).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Cinematic3D;
using SharedLibrary.Intelligence.Continuity.V1;
using Xunit;

namespace IntegrationTests.IdentityL4;

[Trait("Phase", "L4-IdentityContinuity")]
public sealed class IdentityContinuityWitnessTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";

    private static CharacterIdentity Krishna() =>
        CharacterIdentityRegistry.Resolve("narrator", "traditional");

    private static CharacterIdentity Arjuna() =>
        CharacterIdentityRegistry.Resolve("scholar", "traditional");

    private static IdentityContinuityReceipt SignedSnapshot(
        string beatId, CharacterIdentity? identity = null,
        string story = StoryTag, string nativity = NativityTag)
        => IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot(beatId, story, nativity, identity ?? Krishna()),
            D, E, N);

    [Fact]
    public void Snapshot_happy_path_returns_signed_receipt_and_verifies()
    {
        var r = SignedSnapshot("beat_l4_a");
        r.Schema.Should().Be(IdentityContinuityReceipt.SchemaTag);
        r.BeatId.Should().Be("beat_l4_a");
        r.CharacterId.Should().Be("narrator:traditional");
        r.StoryAxisTag.Should().Be(StoryTag);
        r.NativityAxisTag.Should().Be(NativityTag);
        r.IdentityHash.Should().NotBeEmpty();
        r.VoiceDnaHashBlake2b.Should().NotBeEmpty();
        r.AppearanceVectorHashBlake2b.Should().NotBeEmpty();
        IdentityContinuityWitness.VerifyReceipt(r, E, N).Should().BeTrue();
    }

    [Fact]
    public void Snapshot_replay_is_byte_identical_across_beats_for_same_character()
    {
        // Same character (narrator:traditional) in the same (T7, N1)
        // cell across two different beat ids - all three identity
        // axes must be byte-identical; only BeatId differs.
        var a = SignedSnapshot("beat_l4_a");
        var b = SignedSnapshot("beat_l4_b");
        a.IdentityHash.Should().Be(b.IdentityHash);
        a.VoiceDnaHashBlake2b.Should().Be(b.VoiceDnaHashBlake2b);
        a.AppearanceVectorHashBlake2b.Should().Be(b.AppearanceVectorHashBlake2b);
        // BeatId differs -> continuity hash + signature differ.
        a.ContinuityHashBlake2b.Should().NotBe(b.ContinuityHashBlake2b);
    }

    [Fact]
    public void Witness_pass_for_same_character_across_two_beats()
    {
        var a = SignedSnapshot("beat_l4_a");
        var b = SignedSnapshot("beat_l4_b");
        var w = IdentityContinuityWitness.Witness(a, b, D, E, N);
        w.Pass.Should().BeTrue();
        w.FailedAxis.Should().Be(IdentityContinuityWitnessReceipt.AxisNone);
        w.Reason.Should().Contain("continuous").And.Contain("narrator:traditional");
        w.BeatIdA.Should().Be("beat_l4_a");
        w.BeatIdB.Should().Be("beat_l4_b");
        IdentityContinuityWitness.VerifyWitness(w, E, N).Should().BeTrue();
    }

    [Fact]
    public void Witness_replay_is_byte_identical()
    {
        var a = SignedSnapshot("beat_l4_a");
        var b = SignedSnapshot("beat_l4_b");
        var w1 = IdentityContinuityWitness.Witness(a, b, D, E, N);
        var w2 = IdentityContinuityWitness.Witness(a, b, D, E, N);
        w1.WitnessHashBlake2b.Should().Be(w2.WitnessHashBlake2b);
        w1.SignatureHex.Should().Be(w2.SignatureHex);
    }

    [Fact]
    public void Witness_tamper_breaks_verification()
    {
        var a = SignedSnapshot("beat_l4_a");
        var b = SignedSnapshot("beat_l4_b");
        var w = IdentityContinuityWitness.Witness(a, b, D, E, N);
        var bad = w with { Pass = !w.Pass };
        IdentityContinuityWitness.VerifyWitness(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Witness_rejects_different_character_with_character_id_axis()
    {
        var a = SignedSnapshot("beat_l4_a", Krishna());
        var b = SignedSnapshot("beat_l4_b", Arjuna());
        var w = IdentityContinuityWitness.Witness(a, b, D, E, N);
        w.Pass.Should().BeFalse();
        w.FailedAxis.Should().Be(IdentityContinuityWitnessReceipt.AxisCharacterId);
        w.Reason.Should().Contain("broken").And.Contain("character-id");
        IdentityContinuityWitness.VerifyWitness(w, E, N).Should().BeTrue();
    }

    [Fact]
    public void Witness_rejects_different_story_with_story_axis_tag_axis()
    {
        var a = SignedSnapshot("beat_l4_a", Krishna(), story: StoryTag);
        var b = SignedSnapshot("beat_l4_b", Krishna(), story: "T1-other");
        var w = IdentityContinuityWitness.Witness(a, b, D, E, N);
        w.Pass.Should().BeFalse();
        w.FailedAxis.Should().Be(IdentityContinuityWitnessReceipt.AxisStoryTag);
    }

    [Fact]
    public void Witness_rejects_different_nativity_with_nativity_axis_tag_axis()
    {
        var a = SignedSnapshot("beat_l4_a", Krishna(), nativity: NativityTag);
        var b = SignedSnapshot("beat_l4_b", Krishna(), nativity: "N2-tamil");
        var w = IdentityContinuityWitness.Witness(a, b, D, E, N);
        w.Pass.Should().BeFalse();
        // Different nativity changes VoiceDNA hash; FailedAxis walks
        // identifying axes first (story / nativity tags) before
        // hashes, so nativity-axis-tag must trip first.
        w.FailedAxis.Should().Be(IdentityContinuityWitnessReceipt.AxisNativityTag);
    }

    [Fact]
    public void Witness_rejects_voice_dna_mismatch_when_only_voice_hash_differs()
    {
        // Forge a B receipt whose tags match A but VoiceDNA hash is
        // arbitrarily replaced - the witness must still trip on
        // voice-dna axis when story/nativity/identity all match.
        var a = SignedSnapshot("beat_l4_a");
        var bDraft = IdentityContinuityWitness.Snapshot("beat_l4_b", StoryTag, NativityTag, Krishna());
        var bMutated = bDraft with { VoiceDnaHashBlake2b = new string('F', 64) };
        var bSigned = IdentityContinuityWitness.SignReceipt(bMutated, D, E, N);
        var w = IdentityContinuityWitness.Witness(a, bSigned, D, E, N);
        w.Pass.Should().BeFalse();
        w.FailedAxis.Should().Be(IdentityContinuityWitnessReceipt.AxisVoiceDna);
    }

    [Fact]
    public void Witness_rejects_appearance_vector_mismatch_when_only_appearance_differs()
    {
        var a = SignedSnapshot("beat_l4_a");
        var bDraft = IdentityContinuityWitness.Snapshot("beat_l4_b", StoryTag, NativityTag, Krishna());
        var bMutated = bDraft with { AppearanceVectorHashBlake2b = new string('A', 64) };
        var bSigned = IdentityContinuityWitness.SignReceipt(bMutated, D, E, N);
        var w = IdentityContinuityWitness.Witness(a, bSigned, D, E, N);
        w.Pass.Should().BeFalse();
        w.FailedAxis.Should().Be(IdentityContinuityWitnessReceipt.AxisAppearance);
    }

    [Fact]
    public void Witness_rejects_unsigned_receipt_a()
    {
        var aDraft = IdentityContinuityWitness.Snapshot("beat_l4_a", StoryTag, NativityTag, Krishna());
        var b = SignedSnapshot("beat_l4_b");
        Action act = () => IdentityContinuityWitness.Witness(aDraft, b, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("receipt-a-unsigned"));
    }

    [Fact]
    public void Witness_rejects_unsigned_receipt_b()
    {
        var a = SignedSnapshot("beat_l4_a");
        var bDraft = IdentityContinuityWitness.Snapshot("beat_l4_b", StoryTag, NativityTag, Krishna());
        Action act = () => IdentityContinuityWitness.Witness(a, bDraft, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("receipt-b-unsigned"));
    }

    [Fact]
    public void Witness_rejects_tampered_receipt_a_signature()
    {
        var a = SignedSnapshot("beat_l4_a");
        var b = SignedSnapshot("beat_l4_b");
        var aTampered = a with { CharacterId = "scholar:modern" }; // not re-signed
        Action act = () => IdentityContinuityWitness.Witness(aTampered, b, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("receipt-a-signature-invalid"));
    }

    [Fact]
    public void Witness_rejects_equal_beat_ids()
    {
        var a = SignedSnapshot("beat_l4_same");
        var b = SignedSnapshot("beat_l4_same");
        Action act = () => IdentityContinuityWitness.Witness(a, b, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("beat-ids-equal"));
    }

    [Fact]
    public void Snapshot_empty_beat_id_throws()
    {
        Action act = () => IdentityContinuityWitness.Snapshot("", StoryTag, NativityTag, Krishna());
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("beat-id-empty"));
    }

    [Fact]
    public void Snapshot_empty_story_tag_throws()
    {
        Action act = () => IdentityContinuityWitness.Snapshot("beat_l4_a", "", NativityTag, Krishna());
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("story-axis-tag-empty"));
    }

    [Fact]
    public void Identity_continuity_end_to_end_two_beat_T7_N1_witness_signed()
    {
        // The launch plan §L4 DoD: "End-to-end charter test proves
        // the SAME IdentityHash + VoiceDNA + AppearanceVector
        // propagates through two different beats in the same
        // (T7, N1, F1) cell."
        var krishna = Krishna();
        var a = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_t7n1_dialog", StoryTag, NativityTag, krishna),
            D, E, N);
        var b = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_t7n1_climax", StoryTag, NativityTag, krishna),
            D, E, N);

        // Three-axis identity must be byte-identical across beats.
        a.IdentityHash.Should().Be(b.IdentityHash);
        a.VoiceDnaHashBlake2b.Should().Be(b.VoiceDnaHashBlake2b);
        a.AppearanceVectorHashBlake2b.Should().Be(b.AppearanceVectorHashBlake2b);

        // Both receipts verify.
        IdentityContinuityWitness.VerifyReceipt(a, E, N).Should().BeTrue();
        IdentityContinuityWitness.VerifyReceipt(b, E, N).Should().BeTrue();

        // Witness passes and verifies.
        var w = IdentityContinuityWitness.Witness(a, b, D, E, N);
        w.Pass.Should().BeTrue();
        w.CharacterId.Should().Be(krishna.Id);
        w.StoryAxisTag.Should().Be(StoryTag);
        w.NativityAxisTag.Should().Be(NativityTag);
        w.SourceReceiptAHashBlake2b.Should().Be(a.ContinuityHashBlake2b);
        w.SourceReceiptBHashBlake2b.Should().Be(b.ContinuityHashBlake2b);
        IdentityContinuityWitness.VerifyWitness(w, E, N).Should().BeTrue();
    }
}
