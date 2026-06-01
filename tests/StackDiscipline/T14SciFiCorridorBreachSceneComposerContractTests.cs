// Bharat Cinema OS · N23 Wave N23.3 — T14 sci-fi corridor composer contract.
//
// Three facts:
//   1. T14 composer source contains zero pilot AND zero noir tokens.
//   2. T14 ComposerId is 't14-scifi-corridor-breach' and differs
//      from T7/T8/T9 ComposerIds.
//   3. Setting CinematicLiveMovieRunner.DefaultSceneComposer = T14
//      emits a body with T14 sci-fi markers (CorridorFloor /
//      BlastDoorPanel / HoloConsole / EngineerStandin / DroneStandin)
//      absent from T7/T8/T9. Try/finally restores original composer.
//
// Ns: cinema.movie.live.composer.t14.contract

using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class T14SciFiCorridorBreachSceneComposerContractTests
{
    private const string Ns = "cinema.movie.live.composer.t14.contract";

    [Fact(DisplayName = Ns + " | T14 composer source is pilot- AND noir-free")]
    public void T14_Composer_Source_Is_Domain_Pure()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Movie", "V1", "Live",
            "Composition", "Stories", "T14SciFiCorridorBreachSceneComposer.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|t14-composer-missing");

        var text = System.IO.File.ReadAllText(path).ToLowerInvariant();

        string[] pilot = {
            "krishna","arjun","arjuna","sita","shiva","vishnu","ganesh","hanuman",
            "kurukshetra","gandiva","pitambara"
        };
        foreach (var t in pilot)
            text.Should().NotContain(t, Ns + "|pilot-token:" + t);

        string[] noir = { "rain-alley","fedora","saxophone","trenchcoat","informant","detective","neon" };
        foreach (var t in noir)
            text.Should().NotContain(t, Ns + "|noir-positive-token:" + t);
    }

    [Fact(DisplayName = Ns + " | T14 composer id is 't14-scifi-corridor-breach' and distinct from T7/T8/T9")]
    public void T14_ComposerId_Is_t14_And_Distinct()
    {
        var t14 = new T14SciFiCorridorBreachSceneComposer();
        var t9 = new T9DetectiveRainAlleySceneComposer();
        var t8 = new T8FishermanStormSceneComposer();
        var t7 = new T7KrishnaArjunaSceneComposer();

        t14.ComposerId.Should().Be("t14-scifi-corridor-breach",
            Ns + "|t14-composer-id-must-be-stable");
        t14.ComposerId.Should().NotBe(t7.ComposerId);
        t14.ComposerId.Should().NotBe(t8.ComposerId);
        t14.ComposerId.Should().NotBe(t9.ComposerId);
    }

    [Fact(DisplayName = Ns + " | DefaultSceneComposer swap to T14 emits T14 markers absent from T7/T8/T9")]
    public void Runner_DefaultSceneComposer_Swap_To_T14_Returns_T14_Script()
    {
        var original = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            var t14 = new T14SciFiCorridorBreachSceneComposer();
            CinematicLiveMovieRunner.DefaultSceneComposer = t14;

            CinematicLiveMovieRunner.DefaultSceneComposer.Should().BeSameAs(t14);
            CinematicLiveMovieRunner.DefaultSceneComposer.ComposerId
                .Should().Be("t14-scifi-corridor-breach");

            var movie = (CinematicMovieReceipt?)null!;
            var t14Body = CinematicLiveMovieRunner.DefaultSceneComposer.BuildBpyScript(movie);
            t14Body.Should().Contain("CorridorFloor",
                Ns + "|t14-body-must-include-corridor-floor");
            t14Body.Should().Contain("BlastDoorPanel",
                Ns + "|t14-body-must-include-blast-door-panel");
            t14Body.Should().Contain("HoloConsole",
                Ns + "|t14-body-must-include-holo-console");
            t14Body.Should().Contain("EngineerStandin",
                Ns + "|t14-body-must-include-engineer");
            t14Body.Should().Contain("DroneStandin",
                Ns + "|t14-body-must-include-drone");

            var t7Body = new T7KrishnaArjunaSceneComposer().BuildBpyScript(movie);
            var t8Body = new T8FishermanStormSceneComposer().BuildBpyScript(movie);
            var t9Body = new T9DetectiveRainAlleySceneComposer().BuildBpyScript(movie);

            t7Body.Should().NotContain("CorridorFloor",
                Ns + "|t7-body-must-not-include-t14-markers");
            t8Body.Should().NotContain("CorridorFloor",
                Ns + "|t8-body-must-not-include-t14-markers");
            t9Body.Should().NotContain("CorridorFloor",
                Ns + "|t9-body-must-not-include-t14-markers");
            t14Body.Should().NotBe(t7Body);
            t14Body.Should().NotBe(t8Body);
            t14Body.Should().NotBe(t9Body);
        }
        finally
        {
            CinematicLiveMovieRunner.DefaultSceneComposer = original;
        }

        CinematicLiveMovieRunner.DefaultSceneComposer
            .Should().BeSameAs(original,
                Ns + "|finally-block-must-restore-bootstrap-composer");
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
