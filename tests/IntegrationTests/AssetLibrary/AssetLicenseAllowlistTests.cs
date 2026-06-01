// E6.A4b — License allowlist tests (KAN-217).

using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2.Ingest;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A4b")]
public class AssetLicenseAllowlistTests
{
    [Theory]
    [InlineData(AssetLicenseAllowlist.SourceKenney)]
    [InlineData(AssetLicenseAllowlist.SourcePolyHaven)]
    [InlineData(AssetLicenseAllowlist.SourceOpenGameArt)]
    [InlineData(AssetLicenseAllowlist.SourceMozillaCvIndic)]
    public void Accepts_Cc0_For_AllSupportedSources(string source)
    {
        AssetLicenseAllowlist.IsAllowed(source, AssetLicenseAllowlist.LicenseCc0).Should().BeTrue();
        AssetLicenseAllowlist.IsKnownSource(source).Should().BeTrue();
    }

    [Theory]
    [InlineData(AssetLicenseAllowlist.SourceKenney, "ARR-2026")]
    [InlineData(AssetLicenseAllowlist.SourcePolyHaven, "CC-BY-4.0")]
    [InlineData(AssetLicenseAllowlist.SourceOpenGameArt, "GPL-3.0")]
    [InlineData(AssetLicenseAllowlist.SourceMozillaCvIndic, "MIT")]
    public void Rejects_NonCc0_License(string source, string license)
    {
        AssetLicenseAllowlist.IsAllowed(source, license).Should().BeFalse();
    }

    [Theory]
    [InlineData("unknown-vendor", "CC0-1.0")]
    [InlineData("", "CC0-1.0")]
    [InlineData(null, "CC0-1.0")]
    public void Rejects_Unknown_Or_Empty_Source(string? source, string license)
    {
        AssetLicenseAllowlist.IsAllowed(source!, license).Should().BeFalse();
    }

    [Theory]
    [InlineData(AssetLicenseAllowlist.SourceKenney, "")]
    [InlineData(AssetLicenseAllowlist.SourceKenney, null)]
    public void Rejects_Empty_Or_Null_License(string source, string? license)
    {
        AssetLicenseAllowlist.IsAllowed(source, license!).Should().BeFalse();
    }

    [Fact]
    public void KnownSources_Contains_AllFour()
    {
        AssetLicenseAllowlist.KnownSources.Should().BeEquivalentTo(new[]
        {
            AssetLicenseAllowlist.SourceKenney,
            AssetLicenseAllowlist.SourcePolyHaven,
            AssetLicenseAllowlist.SourceOpenGameArt,
            AssetLicenseAllowlist.SourceMozillaCvIndic,
        });
    }

    [Fact]
    public void Reason_Helper_PrefixesNs()
    {
        AssetLicenseAllowlist.Reason("denied").Should().Be("cinema.assets.real.ingest.license|denied");
    }
}
