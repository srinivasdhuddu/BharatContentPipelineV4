// KAN-23 — FirstMovie reference face registry tests.
//
// Locks the three FirstMovie character ids (krishna / arjuna / narrator) to
// stable canonical reference filenames + prompt descriptors. These ids are the
// same ones VoiceService.FirstMovieSpeakerPresets uses, so any drift here
// would split the producer pipeline in half.

using AssetFactoryService.Services.FirstMovie;
using FluentAssertions;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieReferenceFacesTests
{
    [Fact]
    public void All_returns_exactly_three_entries()
    {
        FirstMovieReferenceFaces.All.Should().HaveCount(3);
        FirstMovieReferenceFaces.Ids.Should()
            .BeEquivalentTo(new[] { "krishna", "arjuna", "narrator" });
    }

    [Theory]
    [InlineData("krishna", "krishna.png")]
    [InlineData("arjuna",  "arjuna.png")]
    [InlineData("narrator", "narrator.png")]
    public void TryGet_returns_locked_reference_filename(string id, string expectedFile)
    {
        FirstMovieReferenceFaces.TryGet(id, out var face).Should().BeTrue();
        face!.ReferenceFileName.Should().Be(expectedFile);
        face.CharacterId.Should().Be(id);
        face.PromptDescriptor.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("KRISHNA")]
    [InlineData("  arjuna  ")]
    [InlineData("Narrator")]
    public void TryGet_is_case_insensitive_and_trims(string id)
    {
        FirstMovieReferenceFaces.TryGet(id, out var face).Should().BeTrue();
        face.Should().NotBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("rama")]
    public void TryGet_returns_false_for_unknown_or_empty(string? id)
    {
        FirstMovieReferenceFaces.TryGet(id, out var face).Should().BeFalse();
        face.Should().BeNull();
    }

    [Fact]
    public void Reference_filenames_are_distinct_per_character()
    {
        var files = FirstMovieReferenceFaces.All.Select(f => f.ReferenceFileName).ToArray();
        files.Distinct().Should().HaveCount(files.Length);
    }

    [Fact]
    public void Krishna_and_arjuna_carry_a_lora_narrator_does_not()
    {
        FirstMovieReferenceFaces.TryGet("krishna", out var k).Should().BeTrue();
        FirstMovieReferenceFaces.TryGet("arjuna",  out var a).Should().BeTrue();
        FirstMovieReferenceFaces.TryGet("narrator", out var n).Should().BeTrue();

        k!.LoraFileName.Should().NotBeNullOrWhiteSpace();
        a!.LoraFileName.Should().NotBeNullOrWhiteSpace();
        n!.LoraFileName.Should().BeNull("the narrator is generic and does not need a style LoRA");
    }
}
