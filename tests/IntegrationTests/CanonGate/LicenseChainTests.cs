// E20.G2 — License chain primitive (KAN-300).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.CanonGate.V1.License;
using Xunit;

namespace IntegrationTests.CanonGate;

[Trait("Phase", "Real-CanonGate-G2")]
public sealed class LicenseChainTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static LicenseLink Link(string asset, string issuer, string parent, string license) =>
        LicenseLinkSigner.Sign(LicenseLinkSigner.Assemble(asset, issuer, parent, license), D, E, N);

    private static LicenseChain GoodChain() =>
        LicenseChainSigner.Sign(
            LicenseChainSigner.Assemble("asset-krishna-1", ImmutableArray.Create(
                Link("asset-krishna-1", "iss.genesis", "", "lic-001"),
                Link("asset-krishna-1", "iss.studio",  "lic-001", "lic-002"),
                Link("asset-krishna-1", "iss.studio",  "lic-002", "lic-003")
            ), E, N), D, E, N);

    [Fact]
    public void Good_Chain_Verifies()
    {
        var c = GoodChain();
        LicenseChainSigner.Verify(c, E, N).Should().BeTrue();
        c.Schema.Should().Be(LicenseChain.SchemaTag);
        c.Links.Length.Should().Be(3);
    }

    [Fact]
    public void Link_Refuses_AssetId_Empty()
    {
        Action a = () => LicenseLinkSigner.Assemble("", "iss", "", "lic");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.license|asset-id-empty");
    }

    [Fact]
    public void Link_Refuses_Issuer_Empty()
    {
        Action a = () => LicenseLinkSigner.Assemble("a", "", "", "lic");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.license|issuer-empty");
    }

    [Fact]
    public void Link_Refuses_License_Hash_Empty()
    {
        Action a = () => LicenseLinkSigner.Assemble("a", "iss", "", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.license|license-hash-empty");
    }

    [Fact]
    public void Chain_Refuses_Links_Empty()
    {
        Action a = () => LicenseChainSigner.Assemble("a", ImmutableArray<LicenseLink>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.licensechain|links-empty");
    }

    [Fact]
    public void Chain_Refuses_AssetId_Mismatch()
    {
        Action a = () => LicenseChainSigner.Assemble("asset-X", ImmutableArray.Create(
            Link("asset-Y", "iss", "", "lic-001")), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.licensechain|asset-id-mismatch");
    }

    [Fact]
    public void Chain_Refuses_Genesis_Parent_Not_Empty()
    {
        Action a = () => LicenseChainSigner.Assemble("a", ImmutableArray.Create(
            Link("a", "iss", "lic-prev", "lic-001")), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.licensechain|genesis-parent-not-empty");
    }

    [Fact]
    public void Chain_Refuses_Chain_Broken()
    {
        Action a = () => LicenseChainSigner.Assemble("a", ImmutableArray.Create(
            Link("a", "iss", "", "lic-001"),
            Link("a", "iss", "lic-WRONG", "lic-002")), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.licensechain|chain-broken");
    }

    [Fact]
    public void Chain_Refuses_Link_Unsigned()
    {
        var bad = LicenseLinkSigner.Assemble("a", "iss", "", "lic-001"); // unsigned
        Action act = () => LicenseChainSigner.Assemble("a", ImmutableArray.Create(bad), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.licensechain|link-unsigned");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var c = GoodChain();
        LicenseChainSigner.Verify(c with { AssetId = "asset-other" }, E, N).Should().BeFalse();
    }
}
