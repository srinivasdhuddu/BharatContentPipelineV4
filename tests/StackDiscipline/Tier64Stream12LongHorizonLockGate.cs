// Bharat Cinema OS · Tier 6.4 / Stream 12 Long-Horizon lock gate.
// Env: RUN_TIER6_4_STREAM12_LONG_HORIZON_LOCK=1
// (Class name uses "LongHorizon" — no "live" substring.)
//
// Seals:
//   - Runtime.Cpbr.V1 CPBR trajectory refinement (closed-form, signed)
//   - Runtime.Cultural.V1 17-lane fidelity rubric (sealed table, Telugu-specific floor)

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Runtime.Cpbr.V1;
using SharedLibrary.Intelligence.Runtime.Cultural.V1;
using Xunit;

namespace StackDiscipline.Tier64Stream12LongHorizonLockGate;

public sealed class Tier64Stream12LongHorizonLockGate
{
    private const string NsCpbr = "runtime.cpbr.v1.refinement";
    private const string NsCultural = "runtime.cultural.lane.fidelity";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_4_STREAM12_LONG_HORIZON_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    // ── ungated structural pins ───────────────────────────────────────
    [Fact] public void Schema_Cpbr_Pinned() =>
        CpbrTrajectoryRefinement.SchemaTag.Should().Be("runtime.cpbr.v1.refinement.v1");
    [Fact] public void Schema_CulturalRubric_Pinned() =>
        CulturalLaneFidelityRubric.SchemaTag.Should().Be("runtime.cultural.lane.rubric.v1");
    [Fact] public void Schema_CulturalEntry_Pinned() =>
        CulturalLaneEntry.SchemaTag.Should().Be("runtime.cultural.lane.entry.v1");
    [Fact] public void Ns_Cpbr_Pinned() =>
        CpbrTrajectoryRefiner.Ns.Should().Be(NsCpbr);
    [Fact] public void Ns_Cultural_Pinned() =>
        CulturalLaneFidelityRubricSigner.Ns.Should().Be(NsCultural);
    [Fact] public void CulturalRubric_EntryCount_Locked_17() =>
        CulturalLaneFidelityRubric.ExpectedEntryCount.Should().Be(17);
    [Fact] public void CulturalRubric_EntryCount_Matches_NativityLanes() =>
        CulturalLaneFidelityRubric.ExpectedEntryCount.Should().Be(NativityLaneExtensions.ExpectedCount);
    [Fact] public void Cpbr_ZeroPriorHash_64_Hex() =>
        CpbrTrajectoryRefiner.ZeroPriorHash.Length.Should().Be(64);

    // ── CPBR env-gated ────────────────────────────────────────────────
    [Fact] public void Cpbr_Sign_Verify_RoundTrip()
    {
        if (!Active) return;
        var t = MakeEns("b-1");
        var r = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        CpbrTrajectoryRefiner.Verify(r, E, N).Should().BeTrue();
        r.DeltaHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
        r.RefinedTrajectoryHashBlake2b.Length.Should().Be(64);
    }

    [Fact] public void Cpbr_Determinism_Replay()
    {
        if (!Active) return;
        var t = MakeEns("b-det", divinity: 0.8, awe: 0.7);
        var a = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        var b = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        a.DeltaHashBlake2b.Should().Be(b.DeltaHashBlake2b);
        a.RefinedTrajectoryHashBlake2b.Should().Be(b.RefinedTrajectoryHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Cpbr_Beyond_Realism_Climbs_With_Divinity_And_War()
    {
        if (!Active) return;
        var calm = MakeEns("b-calm", divinity: 0.1, awe: 0.1, warPressure: 0.0, grief: 0.0, intimacy: 0.8);
        var beyond = MakeEns("b-far", divinity: 0.95, awe: 0.95, warPressure: 0.9, grief: 0.5, intimacy: 0.0);
        var rc = CpbrTrajectoryRefiner.Derive(calm,   NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        var rb = CpbrTrajectoryRefiner.Derive(beyond, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        rb.BeyondRealismIntensity.Should().BeGreaterThan(rc.BeyondRealismIntensity);
    }

    [Fact] public void Cpbr_Narrative_Confidence_Drops_With_Fear_Tension()
    {
        if (!Active) return;
        var hopeful = MakeEns("b-h", hope: 0.95, intimacy: 0.8, divinity: 0.7, fear: 0.0, tension: 0.0);
        var fearful = MakeEns("b-f", hope: 0.0,  intimacy: 0.0, divinity: 0.1, fear: 0.95, tension: 0.95);
        var rh = CpbrTrajectoryRefiner.Derive(hopeful, NativityLane.N02Hindi, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        var rf = CpbrTrajectoryRefiner.Derive(fearful, NativityLane.N02Hindi, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        rh.NarrativeConfidence.Should().BeGreaterThan(rf.NarrativeConfidence);
    }

    [Fact] public void Cpbr_Different_Lane_Yields_Different_Trajectory_Hash()
    {
        if (!Active) return;
        var t = MakeEns("b-lane");
        var a = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        var b = CpbrTrajectoryRefiner.Derive(t, NativityLane.N02Hindi,  CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        a.RefinedTrajectoryHashBlake2b.Should().NotBe(b.RefinedTrajectoryHashBlake2b);
    }

    [Fact] public void Cpbr_Different_Prior_Yields_Different_Trajectory_Hash()
    {
        if (!Active) return;
        var t = MakeEns("b-prior");
        var prior2 = "1111111111111111111111111111111111111111111111111111111111111111";
        var a = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        var b = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, prior2, D, N);
        a.RefinedTrajectoryHashBlake2b.Should().NotBe(b.RefinedTrajectoryHashBlake2b);
    }

    [Fact] public void Cpbr_Tamper_Intensity_Breaks_Verify()
    {
        if (!Active) return;
        var t = MakeEns("b-tmp");
        var r = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        var tampered = r with { BeyondRealismIntensity = r.BeyondRealismIntensity + 0.05 };
        CpbrTrajectoryRefiner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact] public void Cpbr_Tamper_RefinedHash_Breaks_Verify()
    {
        if (!Active) return;
        var t = MakeEns("b-tmp2");
        var r = CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        var tampered = r with { RefinedTrajectoryHashBlake2b = new string('A', 64) };
        CpbrTrajectoryRefiner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact] public void Cpbr_Unsigned_Tensor_Refused()
    {
        if (!Active) return;
        var unsigned = EnsEmotionalTensorSigner.Assemble("b-u", 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var act = () => CpbrTrajectoryRefiner.Derive(unsigned, NativityLane.N01Telugu, CpbrTrajectoryRefiner.ZeroPriorHash, D, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCpbr}/tensor-unsigned*");
    }

    [Fact] public void Cpbr_Invalid_PriorHash_Length_Refused()
    {
        if (!Active) return;
        var t = MakeEns("b-bad-prior");
        var act = () => CpbrTrajectoryRefiner.Derive(t, NativityLane.N01Telugu, "deadbeef", D, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCpbr}/prior-hash-length*");
    }

    // ── Cultural rubric env-gated ─────────────────────────────────────
    [Fact] public void CulturalRubric_Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        CulturalLaneFidelityRubricSigner.Verify(r, E, N).Should().BeTrue();
        r.Entries.Length.Should().Be(17);
    }

    [Fact] public void CulturalRubric_Determinism_Replay()
    {
        if (!Active) return;
        var a = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        var b = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        a.RubricHashBlake2b.Should().Be(b.RubricHashBlake2b);
        a.EntriesMerkleHashBlake2b.Should().Be(b.EntriesMerkleHashBlake2b);
    }

    [Fact] public void CulturalRubric_All_17_NativityLanes_Present()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        var present = r.Entries.Select(e => e.LaneTag).ToHashSet();
        foreach (var lane in Enum.GetValues<NativityLane>())
            present.Should().Contain(lane.Tag(), because: $"lane {lane} must appear in rubric");
    }

    [Fact] public void CulturalRubric_LaneTags_StrictlyAscending()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        for (int i = 1; i < r.Entries.Length; i++)
            string.CompareOrdinal(r.Entries[i - 1].LaneTag, r.Entries[i].LaneTag)
                .Should().BeLessThan(0);
    }

    [Fact] public void CulturalRubric_Telugu_Bhakti_Floor_Is_055()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        var telugu = r.Entries.First(e => e.LaneTag == "N01");
        telugu.MinDivinityForBhaktiBeat.Should().Be(0.55);
        telugu.LanguageFamily.Should().Be("Dravidian");
        telugu.RegionalEthosTag.Should().Be("BHK");
        telugu.HallmarkPhrase.Should().Contain("Annamayya");
    }

    [Fact] public void CulturalRubric_Sanskrit_Bhakti_Floor_Highest()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        var sanskrit = r.Entries.First(e => e.LaneTag == "N13");
        sanskrit.MinDivinityForBhaktiBeat.Should().Be(0.60);
    }

    [Fact] public void CulturalRubric_English_Bhakti_Floor_Lowest()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        var en = r.Entries.First(e => e.LaneTag == "N12");
        en.MinDivinityForBhaktiBeat.Should().Be(0.30);
    }

    [Fact] public void CulturalRubric_Tamper_Entry_Breaks_Verify()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        var tampered = r.Entries[0] with { MinDivinityForBhaktiBeat = 0.99 };
        var newEntries = r.Entries.SetItem(0, tampered);
        var bad = r with { Entries = newEntries };
        CulturalLaneFidelityRubricSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void CulturalRubric_Tamper_RubricHash_Breaks_Verify()
    {
        if (!Active) return;
        var r = CulturalLaneFidelityRubricSigner.MintCanonical(D, N);
        var bad = r with { RubricHashBlake2b = new string('F', 64) };
        CulturalLaneFidelityRubricSigner.Verify(bad, E, N).Should().BeFalse();
    }
}
