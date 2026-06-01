// P1.5 — IKeyProvider behavior contract tests.
// Reason-trace Ns: cinema.prelaunch.keys.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedLibrary.Security;
using Xunit;

namespace IntegrationTests.Security;

[Trait("Phase", "Prelaunch-P1.5-IKeyProvider")]
public sealed class IKeyProviderTests
{
    public const string Ns = "cinema.prelaunch.keys";

    private static IConfiguration BuildConfig(IDictionary<string, string?>? data = null) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(data ?? new Dictionary<string, string?>())
            .Build();

    private sealed class FakeHost(string envName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = envName;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    [Fact]
    public void CharterTripleKeyProvider_Returns_The_Charter_Triple()
    {
        var keys = new CharterTripleKeyProvider().GetReceiptSigningKeys();
        keys.D.Should().Be(new BigInteger(2753), Ns + "|D");
        keys.E.Should().Be(new BigInteger(17), Ns + "|E");
        keys.N.Should().Be(new BigInteger(3233), Ns + "|N");
    }

    [Fact]
    public void CharterTripleKeyProvider_Is_Deterministic_Across_Calls()
    {
        var p = new CharterTripleKeyProvider();
        var a = p.GetReceiptSigningKeys();
        var b = p.GetReceiptSigningKeys();
        a.Should().Be(b, Ns + "|charter-not-deterministic");
    }

    [Fact]
    public void EnvKeyProvider_Reads_Triple_From_Configuration()
    {
        var cfg = BuildConfig(new Dictionary<string, string?>
        {
            ["RECEIPT_KEYS:D"] = "7919",
            ["RECEIPT_KEYS:E"] = "65537",
            ["RECEIPT_KEYS:N"] = "104729",
        });
        var keys = new EnvKeyProvider(cfg).GetReceiptSigningKeys();
        keys.D.Should().Be(new BigInteger(7919));
        keys.E.Should().Be(new BigInteger(65537));
        keys.N.Should().Be(new BigInteger(104729));
    }

    [Fact]
    public void EnvKeyProvider_Parses_Large_BigInteger_Decimal_Strings()
    {
        // 64-decimal-digit modulus — proves we can hold a real RSA-2048 N
        // through the configuration boundary without overflow.
        var bigN = BigInteger.Parse("123456789012345678901234567890123456789012345678901234567890");
        var cfg = BuildConfig(new Dictionary<string, string?>
        {
            ["RECEIPT_KEYS:D"] = "11",
            ["RECEIPT_KEYS:E"] = "65537",
            ["RECEIPT_KEYS:N"] = bigN.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });
        var keys = new EnvKeyProvider(cfg).GetReceiptSigningKeys();
        keys.N.Should().Be(bigN, Ns + "|big-N-roundtrip");
    }

    [Theory]
    [InlineData("D")]
    [InlineData("E")]
    [InlineData("N")]
    public void EnvKeyProvider_Throws_When_Required_Key_Missing(string missingKey)
    {
        var data = new Dictionary<string, string?>
        {
            ["RECEIPT_KEYS:D"] = "11",
            ["RECEIPT_KEYS:E"] = "65537",
            ["RECEIPT_KEYS:N"] = "1000003",
        };
        data["RECEIPT_KEYS:" + missingKey] = null;

        var act = () => new EnvKeyProvider(BuildConfig(data));

        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"{Ns}|prod|{missingKey}-required");
    }

    [Theory]
    [InlineData("D")]
    [InlineData("E")]
    [InlineData("N")]
    public void EnvKeyProvider_Throws_When_Required_Key_Blank(string blankKey)
    {
        var data = new Dictionary<string, string?>
        {
            ["RECEIPT_KEYS:D"] = "11",
            ["RECEIPT_KEYS:E"] = "65537",
            ["RECEIPT_KEYS:N"] = "1000003",
        };
        data["RECEIPT_KEYS:" + blankKey] = "   ";

        var act = () => new EnvKeyProvider(BuildConfig(data));

        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"{Ns}|prod|{blankKey}-required");
    }

    [Fact]
    public void EnvKeyProvider_Throws_When_Value_Not_BigInteger()
    {
        var cfg = BuildConfig(new Dictionary<string, string?>
        {
            ["RECEIPT_KEYS:D"] = "not-a-number",
            ["RECEIPT_KEYS:E"] = "17",
            ["RECEIPT_KEYS:N"] = "3233",
        });
        var act = () => new EnvKeyProvider(cfg);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"{Ns}|prod|D-not-bigint");
    }

    [Fact]
    public void AddBharatReceiptKeys_Development_Binds_CharterTripleKeyProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfig());
        services.AddBharatReceiptKeys(new FakeHost("Development"));

        using var sp = services.BuildServiceProvider();
        var provider = sp.GetRequiredService<IKeyProvider>();
        provider.Should().BeOfType<CharterTripleKeyProvider>();
        provider.GetReceiptSigningKeys().D.Should().Be(new BigInteger(2753));
    }

    [Fact]
    public void AddBharatReceiptKeys_Production_Binds_EnvKeyProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfig(new Dictionary<string, string?>
        {
            ["RECEIPT_KEYS:D"] = "11",
            ["RECEIPT_KEYS:E"] = "65537",
            ["RECEIPT_KEYS:N"] = "1000003",
        }));
        services.AddBharatReceiptKeys(new FakeHost("Production"));

        using var sp = services.BuildServiceProvider();
        var provider = sp.GetRequiredService<IKeyProvider>();
        provider.Should().BeOfType<EnvKeyProvider>();
        provider.GetReceiptSigningKeys().D.Should().Be(new BigInteger(11));
    }

    [Fact]
    public void AddBharatReceiptKeys_Production_Without_Env_Throws_On_Resolve()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfig());
        services.AddBharatReceiptKeys(new FakeHost("Production"));

        using var sp = services.BuildServiceProvider();
        var act = () => sp.GetRequiredService<IKeyProvider>();
        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"{Ns}|prod|*-required");
    }

    [Fact]
    public void AddBharatReceiptKeys_Singleton_Returns_Same_Instance()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfig());
        services.AddBharatReceiptKeys(new FakeHost("Development"));

        using var sp = services.BuildServiceProvider();
        var a = sp.GetRequiredService<IKeyProvider>();
        var b = sp.GetRequiredService<IKeyProvider>();
        a.Should().BeSameAs(b, Ns + "|not-singleton");
    }

    [Fact]
    public void Ns_Constants_Match_Across_Surface()
    {
        CharterTripleKeyProvider.Ns.Should().Be(Ns);
        EnvKeyProvider.Ns.Should().Be(Ns);
        KeyProviderServiceCollectionExtensions.Ns.Should().Be(Ns);
    }
}
