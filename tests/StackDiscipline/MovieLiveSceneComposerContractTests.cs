// Bharat Cinema OS \u00b7 N18 Phase U Wave U.6 \u2014 Movie live scene-composer contract.
//
// Lock-gate verification of the `ISceneComposer` seam:
//   1. `CinematicLiveMovieRunner` source contains ZERO forbidden
//      pilot tokens (runner kernel is story-agnostic post-U.6).
//   2. `DefaultSceneComposer` exists and bootstraps to the pilot
//      `T7KrishnaArjunaSceneComposer`.
//   3. Tenant override semantics work: setting `DefaultSceneComposer`
//      to an alternate implementation replaces the bootstrap default
//      (last-write-wins). Test restores the bootstrap default on exit
//      to keep the static state clean for the rest of the suite.
//
// Ns: cinema.movie.live.composer.contract

using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class MovieLiveSceneComposerContractTests
{
    private const string Ns = "cinema.movie.live.composer.contract";

    [Fact(DisplayName = Ns + " | CinematicLiveMovieRunner source is pilot-free")]
    public void Runner_Source_Is_Pilot_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Movie", "V1", "Live",
            "CinematicLiveMovieRunner.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|runner-missing");

        var regex = new System.Text.RegularExpressions.Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var text = System.IO.File.ReadAllText(path);
        var match = regex.Match(text);
        match.Success.Should().BeFalse(
            Ns + "|runner-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | Bootstrap DefaultSceneComposer is T7KrishnaArjunaSceneComposer")]
    public void Default_Composer_Bootstraps_To_Pilot()
    {
        CinematicLiveMovieRunner.DefaultSceneComposer
            .Should().NotBeNull(Ns + "|default-must-be-set");
        CinematicLiveMovieRunner.DefaultSceneComposer
            .Should().BeOfType<T7KrishnaArjunaSceneComposer>(
                Ns + "|bootstrap-must-be-pilot-T7-composer");
        CinematicLiveMovieRunner.DefaultSceneComposer.ComposerId
            .Should().Be("t7-krishna-arjuna");
    }

    [Fact(DisplayName = Ns + " | Tenant can override DefaultSceneComposer (last-wins)")]
    public void Tenant_Override_Replaces_Bootstrap()
    {
        var original = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            var tenant = new FakeSceneComposer();
            CinematicLiveMovieRunner.DefaultSceneComposer = tenant;
            CinematicLiveMovieRunner.DefaultSceneComposer
                .Should().BeSameAs(tenant,
                    Ns + "|tenant-override-must-replace-bootstrap");
        }
        finally
        {
            CinematicLiveMovieRunner.DefaultSceneComposer = original;
        }
    }

    private sealed class FakeSceneComposer : ISceneComposer
    {
        public string ComposerId => "fake-test-only";
        public string BuildBpyScript(CinematicMovieReceipt movie) => "# noop";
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
