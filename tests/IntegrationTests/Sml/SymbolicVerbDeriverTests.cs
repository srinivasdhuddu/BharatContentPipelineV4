// Bharat Cinema OS - Epic G5b tests. SymbolicVerbDeriver cross-
// binding + verb-routing + plan/motif-reactivity suite. Retires D6
// (SML parameter-driven, not symbolic) by proving the motion
// receipt is a function of (signed request, signed tensor, signed
// plan, embodimentId, motif hash) AND that the verb selection is
// a deterministic argmax over (divinity, grief, tension, hope)
// that drives archetype mapping (Ascent/Return -> Hero,
// Threshold -> Villain, Surrender -> Neutral).

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Sml;

[Trait("Phase", "Real-Sml-G5-Deriver")]
public sealed class SymbolicVerbDeriverTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat = "beat_g5b";
    private const string MotifA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MotifB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Embodiment = "embodiment_krishna";

    private static CinemaOsRequest SignedRequest(string jobId = "job_g5b")
    {
        var draft = CinemaOsRequestSigner.Assemble(
            jobId, StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    private static EnsEmotionalTensor SignedTensor(
        string beatId = Beat,
        double tension = 0.2, double divinity = 0.2, double grief = 0.2, double intimacy = 0.2,
        double awe = 0.2, double fear = 0.2, double hope = 0.2, double warPressure = 0.2)
    {
        var draft = EnsEmotionalTensorSigner.Assemble(beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure);
        return EnsEmotionalTensorSigner.Sign(draft, D, E, N);
    }

    private static UpcPerformancePlanReceipt SignedPlan(EnsEmotionalTensor tensor, string storyNodeId = "node_g5b")
    {
        var draft = UpcPerformancePlanSigner.Assemble(
            storyNodeId, "N13Sanskrit", Embodiment, tensor,
            new string('1', 64), new string('2', 64), new string('3', 64),
            new string('4', 64), new string('5', 64), new string('6', 64));
        return UpcPerformancePlanSigner.Sign(draft, D, E, N);
    }

    private static SmlMotionReceipt DeriveAndSign(
        string motifHash = MotifA, string storyNodeId = "node_g5b",
        double divinity = 0.2, double grief = 0.2, double tension = 0.2, double hope = 0.2)
    {
        var request = SignedRequest();
        var tensor = SignedTensor(divinity: divinity, grief: grief, tension: tension, hope: hope);
        var plan = SignedPlan(tensor, storyNodeId);
        var unsigned = SymbolicVerbDeriver.Derive(request, tensor, plan, Embodiment, motifHash);
        return SmlMotionSigner.Sign(unsigned, D, E, N);
    }

    [Fact]
    public void Happy_path_produces_signed_verifying_receipt()
    {
        var r = DeriveAndSign(divinity: 0.9);
        SmlMotionSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(SmlMotionReceipt.SchemaTag);
        r.EmbodimentId.Should().Be(Embodiment);
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = DeriveAndSign(divinity: 0.9);
        var b = DeriveAndSign(divinity: 0.9);
        a.MotionHashBlake2b.Should().Be(b.MotionHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Divinity_dominant_selects_ascent_hero()
    {
        var tensor = SignedTensor(divinity: 0.9, grief: 0.1, tension: 0.1, hope: 0.1);
        SymbolicVerbDeriver.SelectVerb(tensor).Should().Be(SymbolicVerb.Ascent);
        var r = DeriveAndSign(divinity: 0.9);
        r.Archetype.Should().Be(ArchetypeKind.Hero);
        r.ShotId.Should().EndWith("|Ascent");
    }

    [Fact]
    public void Grief_dominant_selects_surrender_neutral()
    {
        var tensor = SignedTensor(divinity: 0.1, grief: 0.9, tension: 0.1, hope: 0.1);
        SymbolicVerbDeriver.SelectVerb(tensor).Should().Be(SymbolicVerb.Surrender);
        var r = DeriveAndSign(grief: 0.9);
        r.Archetype.Should().Be(ArchetypeKind.Neutral);
        r.ShotId.Should().EndWith("|Surrender");
    }

    [Fact]
    public void Tension_dominant_selects_threshold_villain()
    {
        var tensor = SignedTensor(divinity: 0.1, grief: 0.1, tension: 0.9, hope: 0.1);
        SymbolicVerbDeriver.SelectVerb(tensor).Should().Be(SymbolicVerb.Threshold);
        var r = DeriveAndSign(tension: 0.9);
        r.Archetype.Should().Be(ArchetypeKind.Villain);
        r.ShotId.Should().EndWith("|Threshold");
    }

    [Fact]
    public void Hope_dominant_selects_return_hero()
    {
        var tensor = SignedTensor(divinity: 0.1, grief: 0.1, tension: 0.1, hope: 0.9);
        SymbolicVerbDeriver.SelectVerb(tensor).Should().Be(SymbolicVerb.Return);
        var r = DeriveAndSign(hope: 0.9);
        r.Archetype.Should().Be(ArchetypeKind.Hero);
        r.ShotId.Should().EndWith("|Return");
    }

    [Fact]
    public void Plan_change_changes_signature()
    {
        var a = DeriveAndSign(divinity: 0.9, storyNodeId: "node_g5b_a");
        var b = DeriveAndSign(divinity: 0.9, storyNodeId: "node_g5b_b");
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Motif_change_changes_signature()
    {
        var a = DeriveAndSign(divinity: 0.9, motifHash: MotifA);
        var b = DeriveAndSign(divinity: 0.9, motifHash: MotifB);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Verb_change_radically_changes_axes()
    {
        var heroR = DeriveAndSign(divinity: 0.9);
        var villainR = DeriveAndSign(tension: 0.9);
        // Hero base circular=0.9, Villain base circular=0.1, deltas <= 0.10 each
        // So Hero.Circular - Villain.Circular > 0.6
        (heroR.CircularPathBias - villainR.CircularPathBias).Should().BeGreaterThan(0.6);
        (villainR.AngularPathBias - heroR.AngularPathBias).Should().BeGreaterThan(0.6);
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var unsignedRequest = CinemaOsRequestSigner.Assemble(
            "job_g5b", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        var tensor = SignedTensor(divinity: 0.9);
        var plan = SignedPlan(tensor);
        var act = () => SymbolicVerbDeriver.Derive(unsignedRequest, tensor, plan, Embodiment, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.sml.motion|request-unsigned*");
    }

    [Fact]
    public void Plan_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(beatId: "beat_other", divinity: 0.9);
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(beatId: Beat, divinity: 0.9);
        var act = () => SymbolicVerbDeriver.Derive(request, tensorActual, plan, Embodiment, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.sml.motion|plan-beat-mismatch*");
    }

    [Fact]
    public void Empty_embodiment_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor(divinity: 0.9);
        var plan = SignedPlan(tensor);
        var act = () => SymbolicVerbDeriver.Derive(request, tensor, plan, "", MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.sml.motion|embodiment-id-empty*");
    }

    [Fact]
    public void Malformed_motif_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor(divinity: 0.9);
        var plan = SignedPlan(tensor);
        var act = () => SymbolicVerbDeriver.Derive(request, tensor, plan, Embodiment, "not-64-hex");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.sml.motion|motif-hash-not-64hex*");
    }
}
