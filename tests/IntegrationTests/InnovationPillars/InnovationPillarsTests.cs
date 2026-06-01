// E12 — Innovation Pillars 1..5 attestation.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.InnovationPillars.V1;
using Xunit;

namespace IntegrationTests.InnovationPillars;

[Trait("Phase", "Real-InnovationPillars-E12")]
public sealed class InnovationPillarsTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const int Total = 221;

    private static InnovationPillarProof Pillar(InnovationPillarKind k, int passes = Total, string evidence = "EV")
        => InnovationPillarProofSigner.Sign(
            InnovationPillarProofSigner.Assemble(k, Total, passes, evidence + "-" + k), D, E, N);

    private static ImmutableArray<InnovationPillarProof> AllFive()
        => ImmutableArray.Create(
            Pillar(InnovationPillarKind.RouterFiveOfFive),
            Pillar(InnovationPillarKind.HashKeyedReuse),
            Pillar(InnovationPillarKind.ShortCircuitPlanner),
            Pillar(InnovationPillarKind.CohortLearner),
            Pillar(InnovationPillarKind.OpZero));

    private static InnovationPillarsAttestation Build()
        => InnovationPillarsAttestationSigner.Sign(
            InnovationPillarsAttestationSigner.Assemble(Total, AllFive(), E, N), D, E, N);

    [Fact]
    public void Attestation_Verifies()
    {
        var a = Build();
        InnovationPillarsAttestationSigner.Verify(a, E, N).Should().BeTrue();
        a.Pillars.Length.Should().Be(5);
        a.TotalSamples.Should().Be(221);
        a.Schema.Should().Be(InnovationPillarsAttestation.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        Build().AttestationHashBlake2b.Should().Be(Build().AttestationHashBlake2b);
    }

    [Fact]
    public void Pillar_Refuses_Non_Positive_Samples()
    {
        Action a = () => InnovationPillarProofSigner.Assemble(InnovationPillarKind.OpZero, 0, 0, "E");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillar|samples-evaluated-non-positive");
    }

    [Fact]
    public void Pillar_Refuses_Negative_Passes()
    {
        Action a = () => InnovationPillarProofSigner.Assemble(InnovationPillarKind.OpZero, 10, -1, "E");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillar|samples-passed-negative");
    }

    [Fact]
    public void Pillar_Refuses_Passes_Exceeding_Samples()
    {
        Action a = () => InnovationPillarProofSigner.Assemble(InnovationPillarKind.OpZero, 10, 11, "E");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillar|samples-passed-exceeds-evaluated");
    }

    [Fact]
    public void Pillar_Refuses_Empty_Evidence_Hash()
    {
        Action a = () => InnovationPillarProofSigner.Assemble(InnovationPillarKind.OpZero, 10, 10, "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillar|evidence-hash-empty");
    }

    [Fact]
    public void Attestation_Refuses_Non_Positive_Total_Samples()
    {
        Action a = () => InnovationPillarsAttestationSigner.Assemble(0, AllFive(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillars|total-samples-non-positive");
    }

    [Fact]
    public void Attestation_Refuses_Pillar_Count_Other_Than_Five()
    {
        var four = ImmutableArray.Create(
            Pillar(InnovationPillarKind.RouterFiveOfFive),
            Pillar(InnovationPillarKind.HashKeyedReuse),
            Pillar(InnovationPillarKind.ShortCircuitPlanner),
            Pillar(InnovationPillarKind.CohortLearner));
        Action a = () => InnovationPillarsAttestationSigner.Assemble(Total, four, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillars|pillars-not-five");
    }

    [Fact]
    public void Attestation_Refuses_Duplicate_Pillar()
    {
        var dup = ImmutableArray.Create(
            Pillar(InnovationPillarKind.RouterFiveOfFive),
            Pillar(InnovationPillarKind.RouterFiveOfFive),
            Pillar(InnovationPillarKind.ShortCircuitPlanner),
            Pillar(InnovationPillarKind.CohortLearner),
            Pillar(InnovationPillarKind.OpZero));
        Action a = () => InnovationPillarsAttestationSigner.Assemble(Total, dup, E, N);
        a.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Attestation_Refuses_Non_Canonical_Order()
    {
        var swapped = ImmutableArray.Create(
            Pillar(InnovationPillarKind.HashKeyedReuse),
            Pillar(InnovationPillarKind.RouterFiveOfFive),
            Pillar(InnovationPillarKind.ShortCircuitPlanner),
            Pillar(InnovationPillarKind.CohortLearner),
            Pillar(InnovationPillarKind.OpZero));
        Action a = () => InnovationPillarsAttestationSigner.Assemble(Total, swapped, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillars|pillar-order-non-canonical");
    }

    [Fact]
    public void Attestation_Refuses_Sample_Count_Mismatch()
    {
        var mix = ImmutableArray.Create(
            Pillar(InnovationPillarKind.RouterFiveOfFive),
            InnovationPillarProofSigner.Sign(
                InnovationPillarProofSigner.Assemble(InnovationPillarKind.HashKeyedReuse, 100, 100, "E"), D, E, N),
            Pillar(InnovationPillarKind.ShortCircuitPlanner),
            Pillar(InnovationPillarKind.CohortLearner),
            Pillar(InnovationPillarKind.OpZero));
        Action a = () => InnovationPillarsAttestationSigner.Assemble(Total, mix, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.innovation.pillars|pillar-sample-count-mismatch");
    }

    [Fact]
    public void Tamper_Pillar_Inside_Attestation_Breaks_Verify()
    {
        var a = Build();
        var tampered = a.Pillars[0] with { SamplesPassed = a.Pillars[0].SamplesPassed - 1 };
        InnovationPillarsAttestationSigner.Verify(
            a with { Pillars = a.Pillars.SetItem(0, tampered) }, E, N).Should().BeFalse();
    }
}
