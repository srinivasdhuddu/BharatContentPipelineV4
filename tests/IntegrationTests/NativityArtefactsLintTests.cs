// NAT artefacts lint test — shape lock for the Nativity value object + registry.
// Verifies (a) every required file ships, (b) every Language enum value has a registry
// row (no missing cultures), (c) ISO 639-1 codes are unique, (d) ISO 639-3 codes are
// unique, (e) voice locales are BCP-47-shaped (ll-RR), (f) native names are non-empty,
// (g) LanguageConstants.GetCode/GetDisplayName delegate correctly to the registry,
// (h) the ToNativity() extension round-trips cleanly.
using System;
using System.IO;
using System.Linq;
using SharedLibrary.Constants;
using SharedLibrary.Enums;
using SharedLibrary.Models.Nativity;
using Xunit;

namespace IntegrationTests;

public class NativityArtefactsLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Theory]
    [InlineData("src/SharedLibrary/Models/Nativity/Nativity.cs")]
    [InlineData("src/SharedLibrary/Models/Nativity/NativityRegistry.cs")]
    public void RequiredFile_Exists(string relativePath)
    {
        var full = Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Required NAT file missing: {relativePath}");
    }

    [Fact]
    public void Registry_HasOneEntryPerLanguageEnumValue()
    {
        var enumValues = Enum.GetValues<Language>();
        Assert.Equal(enumValues.Length, NativityRegistry.Entries.Length);
        Assert.True(NativityRegistry.IsComplete(),
            "NativityRegistry.Entries is missing rows for one or more Language enum values.");
        foreach (var lang in enumValues)
        {
            var nat = NativityRegistry.For(lang);
            Assert.Equal(lang, nat.Language);
        }
    }

    [Fact]
    public void Iso639_1_AreUniqueAcrossRegistry()
    {
        var dups = NativityRegistry.Entries
            .GroupBy(n => n.Iso639_1, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(dups);
    }

    [Fact]
    public void Iso639_3_AreUniqueAcrossRegistry()
    {
        var dups = NativityRegistry.Entries
            .GroupBy(n => n.Iso639_3, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(dups);
    }

    [Fact]
    public void VoiceLocales_AreBcp47Shaped()
    {
        foreach (var nat in NativityRegistry.Entries)
        {
            Assert.True(nat.VoiceLocale.Length == 5,
                $"VoiceLocale '{nat.VoiceLocale}' for {nat.Language} must be 5 chars (ll-RR).");
            Assert.Equal('-', nat.VoiceLocale[2]);
            Assert.True(char.IsLower(nat.VoiceLocale[0]) && char.IsLower(nat.VoiceLocale[1]),
                $"language part of '{nat.VoiceLocale}' must be lowercase.");
            Assert.True(char.IsUpper(nat.VoiceLocale[3]) && char.IsUpper(nat.VoiceLocale[4]),
                $"region part of '{nat.VoiceLocale}' must be uppercase.");
        }
    }

    [Fact]
    public void NativeNames_AreNonEmpty()
    {
        foreach (var nat in NativityRegistry.Entries)
        {
            Assert.False(string.IsNullOrWhiteSpace(nat.NativeName),
                $"NativeName for {nat.Language} is empty.");
            Assert.False(string.IsNullOrWhiteSpace(nat.EnglishName),
                $"EnglishName for {nat.Language} is empty.");
            Assert.False(string.IsNullOrWhiteSpace(nat.Script),
                $"Script for {nat.Language} is empty.");
        }
    }

    [Fact]
    public void TryFromIso_FindsByBoth_639_1_And_639_3()
    {
        var hi1 = NativityRegistry.TryFromIso("hi");
        var hi3 = NativityRegistry.TryFromIso("hin");
        Assert.NotNull(hi1);
        Assert.NotNull(hi3);
        Assert.Equal(Language.Hindi, hi1!.Language);
        Assert.Equal(Language.Hindi, hi3!.Language);

        Assert.Null(NativityRegistry.TryFromIso("xx"));
        Assert.Null(NativityRegistry.TryFromIso(""));
        Assert.Null(NativityRegistry.TryFromIso(null!));
    }

    [Fact]
    public void LanguageConstants_GetCode_DelegatesToRegistry()
    {
        Assert.Equal("en", LanguageConstants.GetCode(Language.English));
        Assert.Equal("hi", LanguageConstants.GetCode(Language.Hindi));
        Assert.Equal("ta", LanguageConstants.GetCode(Language.Tamil));
        Assert.Equal(NativityRegistry.For(Language.Bengali).Iso639_1,
                     LanguageConstants.GetCode(Language.Bengali));
    }

    [Fact]
    public void LanguageConstants_GetDisplayName_DelegatesToRegistry()
    {
        // English: just "English" (no native parens duplication).
        Assert.Equal("English", LanguageConstants.GetDisplayName(Language.English));
        // Non-English: "EnglishName (NativeName)" composite.
        var hindi = LanguageConstants.GetDisplayName(Language.Hindi);
        Assert.Contains("Hindi", hindi);
        Assert.Contains("हिन्दी", hindi);
    }

    [Fact]
    public void Extension_ToNativity_ReturnsRegistryRow()
    {
        var nat = Language.Tamil.ToNativity();
        Assert.Equal("ta", nat.Iso639_1);
        Assert.Equal("Tamil", nat.Script);
        Assert.Equal("ta-IN", nat.VoiceLocale);
        Assert.False(nat.IsRtl);
        Assert.Contains("Tamil", nat.DisplayLabel);
    }
}
