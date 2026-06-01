// Bharat Cinema OS · N22 Wave N22.2 — contract tests for the
// universal nativity vocabulary registry seam.
//
// Ns: cinema.roster.nativity-vocabulary.contract

using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Roster.V1;
using Xunit;

namespace StackDiscipline;

public sealed class NativityVocabularyRegistryContractTests
{
    private const string Ns = "cinema.roster.nativity-vocabulary.contract";

    [Fact]
    public void Interface_File_Is_Pilot_Vocab_Free()
    {
        // The interface seam itself must never name a pilot character
        // family token. (The bootstrap registry is the quarantine.)
        var repoRoot = FindRepoRoot();
        var path = Path.Combine(repoRoot,
            "src", "SharedLibrary", "Intelligence", "Roster", "V1",
            "INativityVocabularyRegistry.cs");
        File.Exists(path).Should().BeTrue($"{Ns}.interface-file-missing");

        var contents = File.ReadAllText(path).ToLowerInvariant();
        string[] forbiddenTokens =
        {
            "krishna", "arjun", "arjuna", "ram ", "sita",
            "shiva", "vishnu", "ganesh", "hanuman",
            "kurukshetra", "gandiva", "pitambara"
        };
        foreach (var tok in forbiddenTokens)
        {
            contents.Should().NotContain(tok,
                $"{Ns}.interface-pilot-vocab:{tok}");
        }
    }

    [Fact]
    public void Bootstrap_Registry_Returns_Three_Indian_Lexicons_Byte_Identical()
    {
        INativityVocabularyRegistry sut = new BharatBootstrapNativityVocabularyRegistry();

        sut.Count.Should().Be(3, $"{Ns}.bootstrap-count");
        sut.AllNativitySlugs.Should().BeEquivalentTo(
            new[] { "indian_rural", "indian_urban", "indian_mythic" },
            $"{Ns}.bootstrap-slugs");

        // Spot-check each lexicon for membership exactly matching the
        // pre-N22 inline dictionary (byte-identical extraction).
        sut.TryGetLexicon("indian_rural", out var rural).Should().BeTrue();
        rural!.Should().Contain(new[]
        {
            "village","farm","farmer","field","bullock","cow","hut","sari","dhoti","temple",
            "banyan","rice","millet","turban","bindi","ox","cart","well","river","rural",
            "bharat","india","ganga","ram","sita","krishna"
        }, $"{Ns}.bootstrap-rural-lexicon");
        rural.Count.Should().Be(26, $"{Ns}.bootstrap-rural-count");

        sut.TryGetLexicon("indian_urban", out var urban).Should().BeTrue();
        urban!.Count.Should().Be(16, $"{Ns}.bootstrap-urban-count");
        urban.Should().Contain("mumbai").And.Contain("autorickshaw").And.Contain("metro");

        sut.TryGetLexicon("indian_mythic", out var mythic).Should().BeTrue();
        mythic!.Count.Should().Be(18, $"{Ns}.bootstrap-mythic-count");
        mythic.Should().Contain("dharma").And.Contain("karma").And.Contain("krishna");

        // Case-insensitive lookup (critical for byte-identical
        // behaviour with the pre-N22 OrdinalIgnoreCase dict).
        sut.TryGetLexicon("INDIAN_RURAL", out var ruralUpper).Should().BeTrue(
            $"{Ns}.bootstrap-case-insensitive");
        ruralUpper.Should().BeSameAs(rural);

        sut.TryGetLexicon("klingon_battle", out var unknown).Should().BeFalse(
            $"{Ns}.bootstrap-unknown-returns-false");
        unknown.Should().BeNull($"{Ns}.bootstrap-unknown-out-null");
    }

    [Fact]
    public void Null_Registry_Knows_Zero_Nativities()
    {
        INativityVocabularyRegistry sut = new NullNativityVocabularyRegistry();
        sut.Count.Should().Be(0, $"{Ns}.null-count");
        sut.AllNativitySlugs.Should().BeEmpty($"{Ns}.null-slugs");
        sut.TryGetLexicon("indian_rural", out var v).Should().BeFalse(
            $"{Ns}.null-returns-false");
        v.Should().BeNull($"{Ns}.null-out-null");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("BharatContentPipelineV3.slnx not found above test bin dir");
    }
}
