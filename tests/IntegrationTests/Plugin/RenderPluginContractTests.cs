// E26 — Render-tier Plugin Contract.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Plugin.V1;
using Xunit;

namespace IntegrationTests.Plugin;

[Trait("Phase", "Real-Plugin-E26")]
public sealed class RenderPluginContractTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static RenderPluginManifest Manifest(string tier = "claymation", string compat = "kernel-v1")
        => RenderPluginManifestSigner.Sign(
            RenderPluginManifestSigner.Assemble("plg-clay", "Claymation Tier", tier, "1.0.0", "CAPS-HASH", compat),
            D, E, N);

    [Fact]
    public void Manifest_Verifies()
    {
        var m = Manifest();
        RenderPluginManifestSigner.Verify(m, E, N).Should().BeTrue();
        m.Schema.Should().Be(RenderPluginManifest.SchemaTag);
    }

    [Fact]
    public void Contract_Verifies_When_Compat_Match()
    {
        var m = Manifest();
        var c = RenderPluginContractSigner.Sign(
            RenderPluginContractSigner.Assemble(m, "kernel-v1"), D, E, N);
        RenderPluginContractSigner.Verify(c, E, N).Should().BeTrue();
        c.PluginId.Should().Be("plg-clay");
        c.ManifestHashBlake2b.Should().Be(m.ManifestHashBlake2b);
    }

    [Fact]
    public void Determinism_Manifest_And_Contract()
    {
        var ma = Manifest(); var mb = Manifest();
        ma.ManifestHashBlake2b.Should().Be(mb.ManifestHashBlake2b);
        var ca = RenderPluginContractSigner.Sign(RenderPluginContractSigner.Assemble(ma, "kernel-v1"), D, E, N);
        var cb = RenderPluginContractSigner.Sign(RenderPluginContractSigner.Assemble(mb, "kernel-v1"), D, E, N);
        ca.ContractHashBlake2b.Should().Be(cb.ContractHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Plugin_Id()
    {
        Action a = () => RenderPluginManifestSigner.Assemble("", "n", "t", "v", "CAPS", "kv1");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.manifest|plugin-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Plugin_Name()
    {
        Action a = () => RenderPluginManifestSigner.Assemble("id", "", "t", "v", "CAPS", "kv1");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.manifest|plugin-name-empty");
    }

    [Fact]
    public void Refuses_Empty_Render_Tier_Tag()
    {
        Action a = () => RenderPluginManifestSigner.Assemble("id", "n", "", "v", "CAPS", "kv1");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.manifest|render-tier-tag-empty");
    }

    [Fact]
    public void Refuses_Empty_Version()
    {
        Action a = () => RenderPluginManifestSigner.Assemble("id", "n", "t", "", "CAPS", "kv1");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.manifest|version-empty");
    }

    [Fact]
    public void Refuses_Empty_Capabilities_Hash()
    {
        Action a = () => RenderPluginManifestSigner.Assemble("id", "n", "t", "v", "", "kv1");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.manifest|capabilities-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Kernel_Compat()
    {
        Action a = () => RenderPluginManifestSigner.Assemble("id", "n", "t", "v", "CAPS", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.manifest|kernel-compat-tag-empty");
    }

    [Fact]
    public void Contract_Refuses_Unsigned_Manifest()
    {
        var m = RenderPluginManifestSigner.Assemble("id", "n", "t", "v", "CAPS", "kv1");
        Action a = () => RenderPluginContractSigner.Assemble(m, "kv1");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.contract|manifest-unsigned");
    }

    [Fact]
    public void Contract_Refuses_Kernel_Compat_Mismatch()
    {
        var m = Manifest(compat: "kernel-v1");
        Action a = () => RenderPluginContractSigner.Assemble(m, "kernel-v2");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.plugin.contract|kernel-compat-mismatch");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var m = Manifest();
        RenderPluginManifestSigner.Verify(m with { Version = "9.9.9" }, E, N).Should().BeFalse();
    }
}
