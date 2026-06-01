// E6.A4b — Asset ingest fetcher script lint tests (KAN-217).
//
// Asserts that the four CC0 fetcher PS1 scripts exist, are gated by
// RUN_ASSET_INGEST_LIVE=1, and contain no shortcut flags (--force,
// --no-verify) per charter §3.

using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A4b")]
public class AssetIngestScriptLintTests
{
    private static readonly string[] Scripts = new[]
    {
        "fetch_kenney_sprites.ps1",
        "fetch_polyhaven_hdri.ps1",
        "fetch_opengameart_props.ps1",
        "fetch_mozilla_cv_indic.ps1",
    };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root not found");
    }

    private static string ScriptPath(string name) =>
        Path.Combine(FindRepoRoot(), "tools", "asset-library", name);

    [Theory]
    [InlineData("fetch_kenney_sprites.ps1")]
    [InlineData("fetch_polyhaven_hdri.ps1")]
    [InlineData("fetch_opengameart_props.ps1")]
    [InlineData("fetch_mozilla_cv_indic.ps1")]
    public void Script_Exists(string name)
    {
        File.Exists(ScriptPath(name)).Should().BeTrue($"{name} must exist under tools/asset-library/");
    }

    [Theory]
    [InlineData("fetch_kenney_sprites.ps1")]
    [InlineData("fetch_polyhaven_hdri.ps1")]
    [InlineData("fetch_opengameart_props.ps1")]
    [InlineData("fetch_mozilla_cv_indic.ps1")]
    public void Script_Contains_LiveGate(string name)
    {
        var body = File.ReadAllText(ScriptPath(name));
        body.Should().Contain("RUN_ASSET_INGEST_LIVE", $"{name} must gate on RUN_ASSET_INGEST_LIVE=1");
    }

    [Theory]
    [InlineData("fetch_kenney_sprites.ps1")]
    [InlineData("fetch_polyhaven_hdri.ps1")]
    [InlineData("fetch_opengameart_props.ps1")]
    [InlineData("fetch_mozilla_cv_indic.ps1")]
    public void Script_NoForceFlags(string name)
    {
        var body = File.ReadAllText(ScriptPath(name));
        body.Should().NotContain("--force", $"{name} must never use --force (charter §3)");
        body.Should().NotContain("--no-verify", $"{name} must never use --no-verify (charter §3)");
    }

    [Theory]
    [InlineData("fetch_kenney_sprites.ps1", "kenney")]
    [InlineData("fetch_polyhaven_hdri.ps1", "polyhaven")]
    [InlineData("fetch_opengameart_props.ps1", "opengameart")]
    [InlineData("fetch_mozilla_cv_indic.ps1", "mozilla_cv_indic")]
    public void Script_DeclaresKnownSource(string name, string source)
    {
        var body = File.ReadAllText(ScriptPath(name));
        body.Should().Contain($"Source = \"{source}\"",
            $"{name} must write Source = \"{source}\" in its manifest");
    }

    [Fact]
    public void AllowlistJson_Exists_AndCoversAllSources()
    {
        var json = Path.Combine(FindRepoRoot(), "tools", "asset-library", "license_allowlist.json");
        File.Exists(json).Should().BeTrue();
        var body = File.ReadAllText(json);
        new[] { "kenney", "polyhaven", "opengameart", "mozilla_cv_indic", "CC0-1.0" }
            .All(t => body.Contains(t)).Should().BeTrue();
    }
}
