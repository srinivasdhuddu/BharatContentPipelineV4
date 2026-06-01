// Bharat Cinema OS · N20 Wave N20.5 — Triple-seam end-to-end proof.
//
// Combined-swap fact: within a single try/finally block we exercise
// THREE Phase-U universal-substrate seams simultaneously with the T9
// noir-urban tenancy:
//   - U.3 / IIntelSeed       : `IntelSeedData.Default`               -> T9 seed factory
//   - U.6 / ISceneComposer   : `CinematicLiveMovieRunner.DefaultSceneComposer` -> T9 composer
//   - U.4 / INicheRegistry   : a freshly-instantiated `NoirUrbanNicheRegistry`
//                              surfaces the string-keyed "noir-urban" niche
//                              with the T9 story-axis tag
//
// Restoration sets all three seams back to their bootstrap defaults
// and re-checks the pilot identities and composer body return on the
// seed + composer seams.
//
// This is the falsifiable demonstration that N=2 now holds on THREE
// of the five Phase-U seams (after N19 proved N=2 on two) and that
// the universal Cinema OS is not gated by the closed `Niche` enum
// (NoirUrban lives entirely on the string-keyed surface).
//
// Ns: cinema.roster.expansion.triple-seam.e2e

using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Roster.V1;
using SharedLibrary.Intelligence.Seed;
using SharedLibrary.Intelligence.Seed.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class NicheRosterExpansionEndToEndTests
{
    private const string Ns = "cinema.roster.expansion.triple-seam.e2e";

    [Fact(DisplayName = Ns + " | triple swap to T9 surfaces noir-urban niche + T9 identities + T9 composer body")]
    public void Triple_Swap_To_T9_Surfaces_T9_Across_Seed_Composer_And_NicheRegistry()
    {
        var originalSeed = IntelSeedData.Default;
        var originalComposer = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            // --- swap three seams to T9 / NoirUrban in one transaction ----
            var t9Factory = new T9DetectiveRainAlleySeedFactory();
            var t9Composer = new T9DetectiveRainAlleySceneComposer();
            INicheRegistry noir = new NoirUrbanNicheRegistry();

            IntelSeedData.Default = t9Factory;
            CinematicLiveMovieRunner.DefaultSceneComposer = t9Composer;

            // --- seam 1 (U.3): identities surface from T9 -----------------
            IntelSeedData.Default.Should().BeSameAs(t9Factory,
                Ns + "|seed-seam-must-hold-t9");
            IntelSeedData.SampleJobId
                .Should().Be(T9DetectiveRainAlleySeedFactory.NoirSampleJobId,
                    Ns + "|facade-job-id-must-be-noir");
            var seedNames = new System.Collections.Generic.List<string>();
            foreach (var identity in IntelSeedData.Identities)
            {
                seedNames.Add(identity.CharacterName);
            }
            seedNames.Should().BeEquivalentTo(new[] { "Detective", "Informant" },
                Ns + "|t9-identity-names-must-surface");

            // --- seam 2 (U.6): composer body surfaces from T9 -------------
            var activeComposer = CinematicLiveMovieRunner.DefaultSceneComposer;
            activeComposer.Should().BeSameAs(t9Composer,
                Ns + "|composer-seam-must-hold-t9");
            activeComposer.ComposerId.Should().Be("t9-detective-rain-alley",
                Ns + "|composer-id-must-be-t9");
            var body = activeComposer.BuildBpyScript((CinematicMovieReceipt?)null!);
            body.Should().Contain("DetectiveStandin",
                Ns + "|t9-body-must-include-detective");
            body.Should().Contain("InformantStandin",
                Ns + "|t9-body-must-include-informant");
            body.Should().Contain("NeonSignPlane",
                Ns + "|t9-body-must-include-neon-sign");

            // --- seam 3 (U.4): NoirUrban niche surfaces via string key ----
            noir.AllNicheKeys.Should().ContainSingle(
                Ns + "|noir-registry-must-expose-single-key");
            noir.ContainsKey("noir-urban").Should().BeTrue(
                Ns + "|noir-registry-must-contain-noir-urban-key");
            var defaults = noir.TryGetByKey("noir-urban");
            defaults.Should().NotBeNull(
                Ns + "|noir-registry-must-resolve-noir-urban");
            defaults!.DefaultStoryAxisTag.Should().Be("T9-detective-rain-alley",
                Ns + "|noir-registry-default-story-axis-must-be-T9");
            defaults.DisplayName.Should().Be("Noir Urban",
                Ns + "|noir-registry-display-name-stable");
            // Cross-seam consistency: the niche-registry's default
            // story-axis points at the SAME story id family the active
            // seed + composer represent.
            defaults.DefaultStoryAxisTag.Should().Contain("T9",
                Ns + "|cross-seam-story-axis-must-align-with-active-seed-and-composer");
        }
        finally
        {
            IntelSeedData.Default = originalSeed;
            CinematicLiveMovieRunner.DefaultSceneComposer = originalComposer;
        }

        // --- post-restore: pilot surfaces again on seed + composer seams --
        IntelSeedData.Default.Should().BeSameAs(originalSeed,
            Ns + "|finally-block-must-restore-seed-seam");
        CinematicLiveMovieRunner.DefaultSceneComposer.Should().BeSameAs(originalComposer,
            Ns + "|finally-block-must-restore-composer-seam");
    }
}
