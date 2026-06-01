// Bharat Cinema OS · N19 Wave N19.3 — T8 Fisherman-Storm composer contract.
//
// Lock-gate verification that the second registered scene composer
// plugs into the `ISceneComposer` seam (built in N18 Phase U Wave U.6)
// without touching the runner kernel:
//   1. `T8FishermanStormSceneComposer.cs` source contains ZERO
//      forbidden pilot tokens.
//   2. The composer surfaces its own stable `ComposerId`
//      ("t8-fisherman-storm") distinct from the bootstrap T7.
//   3. Tenant override semantics work: assigning the T8 composer to
//      `CinematicLiveMovieRunner.DefaultSceneComposer` replaces the
//      bootstrap default and emits a DIFFERENT bpy script body. Test
//      restores the bootstrap default on exit.
//
// Ns: cinema.movie.live.composer.t8.contract

using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class T8FishermanStormSceneComposerContractTests
{
    private const string Ns = "cinema.movie.live.composer.t8.contract";

    [Fact(DisplayName = Ns + " | T8 composer source is pilot-vocabulary-free")]
    public void T8_Composer_Is_Pilot_Vocabulary_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Movie", "V1", "Live",
            "Composition", "Stories", "T8FishermanStormSceneComposer.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|t8-composer-missing");

        var regex = new System.Text.RegularExpressions.Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var text = System.IO.File.ReadAllText(path);
        var match = regex.Match(text);
        match.Success.Should().BeFalse(
            Ns + "|t8-composer-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | T8 composer id is 't8-fisherman-storm'")]
    public void T8_ComposerId_Is_t8_fisherman_storm()
    {
        var composer = new T8FishermanStormSceneComposer();
        composer.ComposerId.Should().Be("t8-fisherman-storm",
            Ns + "|composer-id-must-be-stable");
        composer.ComposerId.Should().NotBe(
            new T7KrishnaArjunaSceneComposer().ComposerId,
            Ns + "|t8-composer-id-must-differ-from-t7");
    }

    [Fact(DisplayName = Ns + " | DefaultSceneComposer swap to T8 emits T8 script body")]
    public void Runner_DefaultSceneComposer_Swap_To_T8_Returns_T8_Script()
    {
        var original = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            var t8 = new T8FishermanStormSceneComposer();
            CinematicLiveMovieRunner.DefaultSceneComposer = t8;

            CinematicLiveMovieRunner.DefaultSceneComposer
                .Should().BeSameAs(t8,
                    Ns + "|tenant-override-must-replace-bootstrap");
            CinematicLiveMovieRunner.DefaultSceneComposer.ComposerId
                .Should().Be("t8-fisherman-storm",
                    Ns + "|active-composer-id-must-be-t8");

            // Sentinel: prove the body differs from the pilot. We avoid
            // asserting on full byte equality (would be a snapshot test);
            // instead we assert the T8 body contains the coastal-storm
            // marker objects and the T7 body does not.
            var movie = (CinematicMovieReceipt?)null!; // composer ignores the arg
            var t8Body = CinematicLiveMovieRunner.DefaultSceneComposer.BuildBpyScript(movie);
            t8Body.Should().Contain("WoodenBoat",
                Ns + "|t8-body-must-include-wooden-boat");
            t8Body.Should().Contain("FishermanStandin",
                Ns + "|t8-body-must-include-fisherman-standin");

            var t7Body = new T7KrishnaArjunaSceneComposer().BuildBpyScript(movie);
            t7Body.Should().NotContain("WoodenBoat",
                Ns + "|t7-body-must-not-include-t8-markers");
            t7Body.Should().NotBe(t8Body,
                Ns + "|t7-and-t8-bodies-must-differ");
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
