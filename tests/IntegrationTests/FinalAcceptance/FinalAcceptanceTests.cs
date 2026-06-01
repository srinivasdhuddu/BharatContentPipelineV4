// E27 — Final 221-Receipt Acceptance + Launch.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.FinalAcceptance.V1;
using Xunit;

namespace IntegrationTests.FinalAcceptance;

[Trait("Phase", "Real-FinalAcceptance-E27")]
public sealed class FinalAcceptanceTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<string> Receipts(int count = 221)
        => Enumerable.Range(0, count).Select(i => "RECEIPT-" + i.ToString("D3")).ToImmutableArray();

    private static FinalAcceptanceBundle Build(
        bool allGreen = true, int receiptCount = 221)
        => FinalAcceptanceBundleSigner.Sign(
            FinalAcceptanceBundleSigner.Assemble(
                Receipts(receiptCount),
                "PILLARS-HASH", "REPLAY-HASH", "CREATOR-HASH", "JOURNAL-HASH",
                1_746_360_000_000_000L, allGreen),
            D, E, N);

    [Fact]
    public void Final_Bundle_Verifies()
    {
        var b = Build();
        FinalAcceptanceBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.TotalReceipts.Should().Be(221);
        b.ReceiptHashesBlake2b.Length.Should().Be(221);
        b.AllGatesGreen.Should().BeTrue();
        b.Schema.Should().Be(FinalAcceptanceBundle.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        Build().AcceptanceHashBlake2b.Should().Be(Build().AcceptanceHashBlake2b);
    }

    [Fact]
    public void Refuses_Receipt_Count_Less_Than_221()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(
            Receipts(220), "P", "R", "C", "J", 1L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|receipt-count-not-221");
    }

    [Fact]
    public void Refuses_Receipt_Count_More_Than_221()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(
            Receipts(222), "P", "R", "C", "J", 1L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|receipt-count-not-221");
    }

    [Fact]
    public void Refuses_Empty_Receipt_Hash()
    {
        var hashes = Receipts(221).SetItem(0, "");
        Action a = () => FinalAcceptanceBundleSigner.Assemble(hashes, "P", "R", "C", "J", 1L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|receipt-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Pillars_Attestation()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(Receipts(), "", "R", "C", "J", 1L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|pillars-attestation-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Replay_Publication()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(Receipts(), "P", "", "C", "J", 1L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|replay-publication-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Creator_Timeline()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(Receipts(), "P", "R", "", "J", 1L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|creator-timeline-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Self_Journal_Entry()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(Receipts(), "P", "R", "C", "", 1L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|self-journal-entry-hash-empty");
    }

    [Fact]
    public void Refuses_Non_Positive_Accepted_At()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(Receipts(), "P", "R", "C", "J", 0L, true);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|accepted-at-non-positive");
    }

    [Fact]
    public void Refuses_All_Gates_Green_False()
    {
        Action a = () => FinalAcceptanceBundleSigner.Assemble(Receipts(), "P", "R", "C", "J", 1L, false);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.final.221|all-gates-green-false");
    }

    [Fact]
    public void Tamper_Gates_Green_Breaks_Verify()
    {
        var b = Build();
        FinalAcceptanceBundleSigner.Verify(b with { AllGatesGreen = false }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Receipt_Hash_Inside_Bundle_Breaks_Verify()
    {
        var b = Build();
        var tampered = b.ReceiptHashesBlake2b.SetItem(0, "ALIEN-HASH");
        FinalAcceptanceBundleSigner.Verify(b with { ReceiptHashesBlake2b = tampered }, E, N).Should().BeFalse();
    }
}
