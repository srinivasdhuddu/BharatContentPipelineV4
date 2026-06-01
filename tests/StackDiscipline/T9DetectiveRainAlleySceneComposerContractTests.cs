// Bharat Cinema OS · N20 Wave N20.4 — T9 noir-alley composer contract.
//
// Three facts:
//   1. T9 composer source contains ZERO forbidden pilot-vocabulary tokens.
//   2. T9 ComposerId is "t9-detective-rain-alley" and differs from
//      BOTH the T7 pilot ComposerId AND the T8 fisherman-storm ComposerId.
//   3. Setting `CinematicLiveMovieRunner.DefaultSceneComposer = T9`
//      emits a body containing T9 noir markers (DetectiveStandin,
//      InformantStandin, NeonSignPlane), absent from T7 and T8.
//      Try/finally restores the original composer.
//
// Ns: cinema.movie.live.composer.t9.contract

using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class T9DetectiveRainAlleySceneComposerContractTests
{
    private const string Ns = "cinema.movie.live.composer.t9.contract";

    [Fact(DisplayName = Ns + " | T9 composer source is pilot-vocabulary-free")]
    public void T9_Composer_Is_Pilot_Vocabulary_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Movie", "V1", "Live",
            "Composition", "Stories", "T9DetectiveRainAlleySceneComposer.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|t9-composer-missing");

        var regex = new System.Text.RegularExpressions.Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var text = System.IO.File.ReadAllText(path);
        var match = regex.Match(text);
        match.Success.Should().BeFalse(
            Ns + "|t9-composer-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | T9 composer id is 't9-detective-rain-alley' and differs from T7 and T8")]
    public void T9_ComposerId_Is_t9_detective_rain_alley_And_Distinct()
    {
        var t9 = new T9DetectiveRainAlleySceneComposer();
        var t8 = new T8FishermanStormSceneComposer();
        var t7 = new T7KrishnaArjunaSceneComposer();

        t9.ComposerId.Should().Be("t9-detective-rain-alley",
            Ns + "|t9-composer-id-must-be-stable");
        t9.ComposerId.Should().NotBe(t7.ComposerId,
            Ns + "|t9-composer-id-must-differ-from-t7");
        t9.ComposerId.Should().NotBe(t8.ComposerId,
            Ns + "|t9-composer-id-must-differ-from-t8");
    }

    [Fact(DisplayName = Ns + " | DefaultSceneComposer swap to T9 emits T9 markers absent from T7 and T8")]
    public void Runner_DefaultSceneComposer_Swap_To_T9_Returns_T9_Script()
    {
        var original = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            var t9 = new T9DetectiveRainAlleySceneComposer();
            CinematicLiveMovieRunner.DefaultSceneComposer = t9;

            CinematicLiveMovieRunner.DefaultSceneComposer
                .Should().BeSameAs(t9,
                    Ns + "|tenant-override-must-replace-bootstrap");
            CinematicLiveMovieRunner.DefaultSceneComposer.ComposerId
                .Should().Be("t9-detective-rain-alley",
                    Ns + "|active-composer-id-must-be-t9");

            var movie = (CinematicMovieReceipt?)null!;
            var t9Body = CinematicLiveMovieRunner.DefaultSceneComposer.BuildBpyScript(movie);
            t9Body.Should().Contain("DetectiveStandin",
                Ns + "|t9-body-must-include-detective-standin");
            t9Body.Should().Contain("InformantStandin",
                Ns + "|t9-body-must-include-informant-standin");
            t9Body.Should().Contain("NeonSignPlane",
                Ns + "|t9-body-must-include-neon-sign");

            var t7Body = new T7KrishnaArjunaSceneComposer().BuildBpyScript(movie);
            var t8Body = new T8FishermanStormSceneComposer().BuildBpyScript(movie);
            t7Body.Should().NotContain("DetectiveStandin",
                Ns + "|t7-body-must-not-include-t9-markers");
            t8Body.Should().NotContain("DetectiveStandin",
                Ns + "|t8-body-must-not-include-t9-markers");
            t9Body.Should().NotBe(t7Body,
                Ns + "|t9-and-t7-bodies-must-differ");
            t9Body.Should().NotBe(t8Body,
                Ns + "|t9-and-t8-bodies-must-differ");
        }
        finally
        {
            CinematicLiveMovieRunner.DefaultSceneComposer = original;
        }

        CinematicLiveMovieRunner.DefaultSceneComposer
            .Should().BeSameAs(original,
                Ns + "|finally-block-must-restore-bootstrap");
    }

    private static string RepoRoot()
    {
        var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir is not null &&
               !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName
            ?? throw new System.IO.DirectoryNotFoundException("repo-root-not-found");
    }
}
