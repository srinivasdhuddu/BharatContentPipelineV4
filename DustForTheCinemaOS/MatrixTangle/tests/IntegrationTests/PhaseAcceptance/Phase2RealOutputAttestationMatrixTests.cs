// P2.12 Addendum — Charter-eligible shape tests for
// Phase2RealOutputAttestationMatrix + Phase2RealOutputAttestationReceipt.
// Does NOT assert any machine-specific byte hashes (those are
// operator artefacts at attestation time).
// Reason-trace Ns: cinema.phase2.real-output-attestation.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.PhaseAcceptance;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.PhaseAcceptance;

[Trait("Phase", "Phase2-P2.12-RealOutputAttestation")]
public sealed class Phase2RealOutputAttestationMatrixTests
{
    public const string Ns = "cinema.phase2.real-output-attestation";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    [Fact(DisplayName = Ns + " | matrix Ns pinned")]
    public void Matrix_Ns()
        => Phase2RealOutputAttestationMatrix.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | CanonicalRowCount = 13")]
    public void Row_Count()
        => Phase2RealOutputAttestationMatrix.CanonicalRowCount.Should().Be(13);

    [Fact(DisplayName = Ns + " | signer Ns pinned")]
    public void Signer_Ns()
        => Phase2RealOutputAttestationReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | schema tag v1 pinned")]
    public void Schema_Tag()
        => Phase2RealOutputAttestationReceipt.SchemaTag
            .Should().Be("cinema.phase-2.real-output-attestation.v1");

    [Fact(DisplayName = Ns + " | Canonicalize is Ordinal-sorted pipe-joined")]
    public void Canon_Format()
    {
        var rows = new[]
        {
            new Phase2RealOutputRow("T03", "renders/T03/final.mp4", 1000, "AB"),
            new Phase2RealOutputRow("T01", "renders/T01/final.mp4",  500, "CD"),
            new Phase2RealOutputRow("T02", "renders/T02/final.mp4",  750, "EF"),
        };
        var canon = Phase2RealOutputAttestationMatrix.Canonicalize(rows);
        canon.Should().Be("T01=500=CD|T02=750=EF|T03=1000=AB");
    }

    [Fact(DisplayName = Ns + " | Canonicalize(null) throws")]
    public void Canon_Null()
    {
        Action act = () => Phase2RealOutputAttestationMatrix.Canonicalize(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | AttestationHashHex is 16 uppercase hex deterministic")]
    public void Att_Hash_Shape()
    {
        var rows = new[]
        {
            new Phase2RealOutputRow("T01", "renders/T01/final.mp4", 100, "AA"),
            new Phase2RealOutputRow("T02", "renders/T02/final.mp4", 200, "BB"),
        };
        var a = Phase2RealOutputAttestationMatrix.AttestationHashHex(rows);
        var b = Phase2RealOutputAttestationMatrix.AttestationHashHex(rows);
        a.Length.Should().Be(16);
        a.Should().MatchRegex("^[0-9A-F]{16}$");
        a.Should().Be(b);
    }

    [Fact(DisplayName = Ns + " | HashHex16 shape + null guard")]
    public void HashHex16()
    {
        var h = Phase2RealOutputAttestationMatrix.HashHex16("payload");
        h.Length.Should().Be(16);
        h.Should().MatchRegex("^[0-9A-F]{16}$");
        Action act = () => Phase2RealOutputAttestationMatrix.HashHex16(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | sign + verify round-trip on synthetic 13-row receipt")]
    public void Sign_Verify_RoundTrip()
    {
        var receipt = DraftReceipt();
        var signed  = Phase2RealOutputAttestationReceiptSigner.Sign(receipt, D, E, N);
        Phase2RealOutputAttestationReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tamper on RowCount fails verify")]
    public void Tamper_RowCount()
    {
        var s = Phase2RealOutputAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { RowCount = 12 };
        Phase2RealOutputAttestationReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on RowsCanonical fails verify")]
    public void Tamper_Canon()
    {
        var s = Phase2RealOutputAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { RowsCanonical = "tampered" };
        Phase2RealOutputAttestationReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on AttestationHashHex fails verify")]
    public void Tamper_Hash()
    {
        var s = Phase2RealOutputAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { AttestationHashHex = "DEADBEEFDEADBEEF" };
        Phase2RealOutputAttestationReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on ParentAcceptanceHashHex fails verify")]
    public void Tamper_Parent()
    {
        var s = Phase2RealOutputAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var t = s with { ParentAcceptanceHashHex = "DEADBEEFDEADBEEF" };
        Phase2RealOutputAttestationReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | tamper on a Row Bytes fails verify")]
    public void Tamper_Row_Bytes()
    {
        var s = Phase2RealOutputAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var bad = s.Rows[0] with { FinalMp4Bytes = 999_999 };
        var t = s with { Rows = s.Rows.SetItem(0, bad) };
        Phase2RealOutputAttestationReceiptSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Verify(null) returns false")]
    public void Verify_Null()
        => Phase2RealOutputAttestationReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Verify with empty SignatureHex returns false")]
    public void Verify_Empty_Sig()
    {
        var r = DraftReceipt() with { ContentHashBlake2b = "abc", SignatureHex = "" };
        Phase2RealOutputAttestationReceiptSigner.Verify(r, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | Sign(null) throws")]
    public void Sign_Null()
    {
        Action act = () => Phase2RealOutputAttestationReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | CanonicalJson deterministic")]
    public void Canon_Det()
    {
        var r = DraftReceipt();
        Phase2RealOutputAttestationReceiptSigner.CanonicalJson(r)
            .Should().Equal(Phase2RealOutputAttestationReceiptSigner.CanonicalJson(r));
    }

    private static Phase2RealOutputAttestationReceipt DraftReceipt()
    {
        var rows = Enumerable.Range(1, 13)
            .Select(i => new Phase2RealOutputAttestationRow(
                StoryId:            "T" + i.ToString("D2"),
                FinalMp4RelPath:    "renders/T" + i.ToString("D2") + "/final.mp4",
                FinalMp4Bytes:      i * 1000L,
                FinalMp4Blake2bHex: new string('A', 64)))
            .ToImmutableArray();
        var rowsForCanon = rows.Select(r => new Phase2RealOutputRow(
            r.StoryId, r.FinalMp4RelPath, r.FinalMp4Bytes, r.FinalMp4Blake2bHex)).ToArray();
        return new Phase2RealOutputAttestationReceipt(
            Schema:                  Phase2RealOutputAttestationReceipt.SchemaTag,
            RowCount:                rows.Length,
            Rows:                    rows,
            RowsCanonical:           Phase2RealOutputAttestationMatrix.Canonicalize(rowsForCanon),
            AttestationHashHex:      Phase2RealOutputAttestationMatrix.AttestationHashHex(rowsForCanon),
            ParentAcceptanceHashHex: "ABCDEF0123456789",
            GeneratedAtUtcIso:       "2026-05-04T12:00:00Z",
            OperatorId:              "bcp-test",
            BlenderVersion:          "5.1.1",
            FfmpegVersion:           "8.1",
            HostMachineLabel:        "test-host",
            ContentHashBlake2b:      "",
            SignatureHex:            "");
    }
}
