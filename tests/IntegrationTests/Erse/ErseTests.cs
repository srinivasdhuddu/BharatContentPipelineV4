// E49 — ERSE (Cinematic Possibility Exploration).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Erse.V1;
using Xunit;

namespace IntegrationTests.Erse;

[Trait("Phase", "Real-Erse-E49")]
public sealed class ErseTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ErseProposal P(ErseVariantAxis axis, int beat = 7)
        => ErseProposalSigner.Sign(
            ErseProposalSigner.Assemble(beat, axis, axis + "-tag", "SEED-" + axis, scoreThousandths: 750),
            D, E, N);

    private static ImmutableArray<ErseProposal> AllFour()
        => ImmutableArray.Create(
            P(ErseVariantAxis.Pacing),
            P(ErseVariantAxis.Framing),
            P(ErseVariantAxis.Silence),
            P(ErseVariantAxis.Scoring));

    private static ErseProposalBundle Build()
        => ErseProposalBundleSigner.Sign(
            ErseProposalBundleSigner.Assemble("JOB-ERSE", 7, AllFour(), E, N), D, E, N);

    [Fact]
    public void Bundle_Verifies()
    {
        var b = Build();
        ErseProposalBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.Proposals.Length.Should().Be(4);
        b.Schema.Should().Be(ErseProposalBundle.SchemaTag);
        foreach (var p in b.Proposals) p.NeverGatesDeterminism.Should().BeTrue();
    }

    [Fact]
    public void Determinism()
    {
        Build().BundleHashBlake2b.Should().Be(Build().BundleHashBlake2b);
    }

    [Fact]
    public void Proposal_Refuses_Negative_Beat_Index()
    {
        Action a = () => ErseProposalSigner.Assemble(-1, ErseVariantAxis.Pacing, "v", "S", 100);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.proposal|beat-index-negative");
    }

    [Fact]
    public void Proposal_Refuses_Empty_Variant_Tag()
    {
        Action a = () => ErseProposalSigner.Assemble(0, ErseVariantAxis.Pacing, "", "S", 100);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.proposal|variant-tag-empty");
    }

    [Fact]
    public void Proposal_Refuses_Empty_Seed_Hash()
    {
        Action a = () => ErseProposalSigner.Assemble(0, ErseVariantAxis.Pacing, "v", "", 100);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.proposal|seed-hash-empty");
    }

    [Fact]
    public void Proposal_Refuses_Score_Out_Of_Range()
    {
        Action a = () => ErseProposalSigner.Assemble(0, ErseVariantAxis.Pacing, "v", "S", 1001);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.proposal|score-thousandths-out-of-range");
    }

    [Fact]
    public void Proposal_Refuses_Sign_When_Gates_Determinism()
    {
        var bad = ErseProposalSigner.Assemble(0, ErseVariantAxis.Pacing, "v", "S", 100)
            with { NeverGatesDeterminism = false };
        Action a = () => ErseProposalSigner.Sign(bad, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.proposal|never-gates-determinism-false");
    }

    [Fact]
    public void Bundle_Refuses_Empty_Job_Id()
    {
        Action a = () => ErseProposalBundleSigner.Assemble("", 0, AllFour(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.bundle|job-id-empty");
    }

    [Fact]
    public void Bundle_Refuses_Empty_Proposals()
    {
        Action a = () => ErseProposalBundleSigner.Assemble("J", 0, ImmutableArray<ErseProposal>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.bundle|proposals-empty");
    }

    [Fact]
    public void Bundle_Refuses_Beat_Index_Mismatch()
    {
        var mix = ImmutableArray.Create(
            P(ErseVariantAxis.Pacing, beat: 7),
            P(ErseVariantAxis.Framing, beat: 8),
            P(ErseVariantAxis.Silence, beat: 7),
            P(ErseVariantAxis.Scoring, beat: 7));
        Action a = () => ErseProposalBundleSigner.Assemble("J", 7, mix, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.bundle|proposal-beat-index-mismatch");
    }

    [Fact]
    public void Bundle_Refuses_Axis_Duplicate()
    {
        var dup = ImmutableArray.Create(
            P(ErseVariantAxis.Pacing),
            P(ErseVariantAxis.Pacing),
            P(ErseVariantAxis.Silence),
            P(ErseVariantAxis.Scoring));
        Action a = () => ErseProposalBundleSigner.Assemble("J", 7, dup, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erse.bundle|proposal-axis-duplicate");
    }

    [Fact]
    public void Tamper_Proposal_Inside_Bundle_Breaks_Verify()
    {
        var b = Build();
        var tampered = b.Proposals[0] with { VariantTag = "ALIEN" };
        ErseProposalBundleSigner.Verify(b with { Proposals = b.Proposals.SetItem(0, tampered) }, E, N).Should().BeFalse();
    }
}
