// P1.9 — Tests for the BackupAttestationReceipt schema + signer.
// Reason-trace Ns: cinema.prelaunch.backupdr.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.BackupDr;

[Trait("Phase", "Prelaunch-P1.9-BackupDr")]
public sealed class BackupAttestationReceiptTests
{
    public const string Ns = "cinema.prelaunch.backupdr";

    // Charter triple
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static BackupAttestationReceipt Draft(
        string scenario = "A",
        string[]? volumes  = null,
        string[]? hashes   = null,
        long elapsed = 1800)
        => new(
            Schema:                BackupAttestationReceipt.SchemaTag,
            Scenario:              scenario,
            DatabaseName:          "bharat",
            Volumes:               volumes ?? new[] { "sqlserver_data" },
            ArchiveHashesBlake2b:  hashes  ?? new[] { "ABCD1234" },
            RestoreElapsedSeconds: elapsed,
            CompletedAtUtcIso:     "2026-05-14T03:00:00Z",
            OperatorId:            "ops-charter",
            ContentHashBlake2b:    "",
            SignatureHex:          "");

    [Fact(DisplayName = Ns + " | schema tag is pinned (cinema.backup.attestation.v1)")]
    public void Schema_Is_Pinned()
        => BackupAttestationReceipt.SchemaTag.Should().Be("cinema.backup.attestation.v1");

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = BackupAttestationReceiptSigner.Sign(Draft(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        BackupAttestationReceiptSigner.Verify(signed, E, N)
            .Should().BeTrue(Ns + "|round-trip-verify-failed");
    }

    [Fact(DisplayName = Ns + " | tampered receipt fails verify")]
    public void Tampered_Receipt_Fails_Verify()
    {
        var signed   = BackupAttestationReceiptSigner.Sign(Draft(), D, E, N);
        var tampered = signed with { Scenario = "X" };
        BackupAttestationReceiptSigner.Verify(tampered, E, N)
            .Should().BeFalse(Ns + "|tampered-receipt-verifies");
    }

    [Fact(DisplayName = Ns + " | canonical JSON sorts Volumes (order independent)")]
    public void Canonical_Json_Sorts_Volumes()
    {
        var a = Draft(volumes: new[] { "rabbitmq_data", "sqlserver_data", "bharat_media" });
        var b = Draft(volumes: new[] { "bharat_media",  "rabbitmq_data",  "sqlserver_data" });
        var ja = BackupAttestationReceiptSigner.CanonicalJson(a);
        var jb = BackupAttestationReceiptSigner.CanonicalJson(b);
        Convert.ToBase64String(ja).Should().Be(Convert.ToBase64String(jb),
            Ns + "|volumes-canonical-order-dependent");
    }

    [Fact(DisplayName = Ns + " | canonical JSON sorts ArchiveHashesBlake2b (order independent)")]
    public void Canonical_Json_Sorts_Hashes()
    {
        var a = Draft(hashes: new[] { "ZZZZ", "AAAA", "MMMM" });
        var b = Draft(hashes: new[] { "AAAA", "MMMM", "ZZZZ" });
        var ja = BackupAttestationReceiptSigner.CanonicalJson(a);
        var jb = BackupAttestationReceiptSigner.CanonicalJson(b);
        Convert.ToBase64String(ja).Should().Be(Convert.ToBase64String(jb),
            Ns + "|hashes-canonical-order-dependent");
    }

    [Fact(DisplayName = Ns + " | sign is deterministic for the same input")]
    public void Sign_Is_Deterministic()
    {
        var s1 = BackupAttestationReceiptSigner.Sign(Draft(), D, E, N);
        var s2 = BackupAttestationReceiptSigner.Sign(Draft(), D, E, N);
        s1.ContentHashBlake2b.Should().Be(s2.ContentHashBlake2b);
        s1.SignatureHex.Should().Be(s2.SignatureHex);
    }

    [Fact(DisplayName = Ns + " | Verify returns false on null / empty hash / empty signature")]
    public void Verify_Hardens_Against_Empty_Fields()
    {
        BackupAttestationReceiptSigner.Verify(null!, E, N).Should().BeFalse();
        var draft = Draft();
        BackupAttestationReceiptSigner.Verify(draft, E, N).Should().BeFalse();
        var halfSigned = draft with { ContentHashBlake2b = "AB", SignatureHex = "" };
        BackupAttestationReceiptSigner.Verify(halfSigned, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | signer Ns matches reason-trace contract")]
    public void Signer_Ns_Pinned()
        => BackupAttestationReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign rejects null receipt with ArgumentNullException")]
    public void Sign_Rejects_Null()
    {
        ((Action)(() => BackupAttestationReceiptSigner.Sign(null!, D, E, N)))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | scenario field round-trips for all 4 supported scenarios")]
    public void All_Four_Scenarios_RoundTrip()
    {
        foreach (var scenario in new[] { "A", "B", "C", "D" })
        {
            var signed = BackupAttestationReceiptSigner.Sign(Draft(scenario: scenario), D, E, N);
            BackupAttestationReceiptSigner.Verify(signed, E, N)
                .Should().BeTrue(Ns + "|scenario-" + scenario + "-roundtrip-failed");
            signed.Scenario.Should().Be(scenario);
        }
    }
}
