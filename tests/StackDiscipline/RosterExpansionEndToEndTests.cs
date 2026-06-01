// Bharat Cinema OS · N19 Wave N19.4 — Roster-expansion end-to-end seam proof.
//
// Combined-swap fact: within a single try/finally block we replace BOTH
// universal-substrate static defaults
//   - `IntelSeedData.Default`               (U.3 / IIntelSeed seam)
//   - `CinematicLiveMovieRunner.DefaultSceneComposer` (U.6 / ISceneComposer seam)
// with their T8 implementations, prove the active surfaces are the T8
// identities and the T8 bpy body simultaneously, then restore the
// originals and re-prove the bootstrap pilot surface.
//
// This is the falsifiable demonstration that the two Phase-U seams
// accept a SECOND, genre-different story (coastal-storm) with ZERO
// edits to the runner kernel or analyzer allow-paths.
//
// Ns: cinema.roster.expansion.e2e

using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Seed;
using SharedLibrary.Intelligence.Seed.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class RosterExpansionEndToEndTests
{
    private const string Ns = "cinema.roster.expansion.e2e";

    [Fact(DisplayName = Ns + " | combined seed+composer swap to T8 surfaces T8 across both seams")]
    public void Combined_Swap_To_T8_Surfaces_T8_Identities_And_T8_Composer_Body()
    {
        var originalSeed = IntelSeedData.Default;
        var originalComposer = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            // --- swap both seams to T8 in one transaction ----------------
            var t8Factory = new T8FishermanStormSeedFactory();
            var t8Composer = new T8FishermanStormSceneComposer();

            IntelSeedData.Default = t8Factory;
            CinematicLiveMovieRunner.DefaultSceneComposer = t8Composer;

            // --- seam 1: identities surface from T8 ----------------------
            IntelSeedData.Default.Should().BeSameAs(t8Factory,
                Ns + "|seed-seam-must-hold-t8");
            IntelSeedData.SampleJobId
                .Should().Be(T8FishermanStormSeedFactory.CoastalSampleJobId,
                    Ns + "|facade-job-id-must-be-coastal");
            var names = new System.Collections.Generic.List<string>();
            foreach (var identity in IntelSeedData.Identities) { names.Add(identity.CharacterName); }
            names.Should().BeEquivalentTo(new[] { "Fisherman", "Child" },
                Ns + "|t8-identity-names-must-surface");

            // --- seam 2: composer body surfaces from T8 ------------------
            var activeComposer = CinematicLiveMovieRunner.DefaultSceneComposer;
            activeComposer.Should().BeSameAs(t8Composer,
                Ns + "|composer-seam-must-hold-t8");
            activeComposer.ComposerId.Should().Be("t8-fisherman-storm",
                Ns + "|composer-id-must-be-t8");

            var body = activeComposer.BuildBpyScript((CinematicMovieReceipt?)null!);
            body.Should().Contain("WoodenBoat",
                Ns + "|t8-body-must-include-wooden-boat");
            body.Should().Contain("FishermanStandin",
                Ns + "|t8-body-must-include-fisherman-standin");
            body.Should().Contain("ChildStandin",
                Ns + "|t8-body-must-include-child-standin");
        }
        finally
        {
            IntelSeedData.Default = originalSeed;
            CinematicLiveMovieRunner.DefaultSceneComposer = originalComposer;
        }

        // --- post-restore: pilot surfaces again on both seams ------------
        IntelSeedData.Default.Should().BeSameAs(originalSeed,
            Ns + "|finally-block-must-restore-seed-seam");
        CinematicLiveMovieRunner.DefaultSceneComposer.Should().BeSameAs(originalComposer,
            Ns + "|finally-block-must-restore-composer-seam");
    }
}
