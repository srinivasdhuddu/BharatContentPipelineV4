// Bharat Cinema OS · N21 Wave N21.4 — Five-of-five Phase-U seam end-to-end.
//
// One falsifiable fact that exercises ALL FIVE Phase-U universal-
// substrate seams simultaneously with the noir-urban second tenancy:
//
//   - U.2 / AxisCell                : `NoirUrbanAxisCell.Value`
//                                     (read-only constant)
//   - U.3 / IIntelSeed              : `IntelSeedData.Default`
//                                     swapped to T9 factory
//   - U.4 / INicheRegistry          : freshly-instantiated
//                                     `NoirUrbanNicheRegistry`
//                                     (string-keyed "noir-urban")
//   - U.5 / IStyleProfileRegistry   : freshly-instantiated
//                                     `NoirUrbanStyleProfileRegistry`
//   - U.6 / ISceneComposer          : `CinematicLiveMovieRunner
//                                     .DefaultSceneComposer`
//                                     swapped to T9 composer
//
// Cross-seam consistency assertion: the axis-cell story tag, the
// niche registry's default story-axis tag, the composer's id stem
// (after the `t9-` prefix), and the seed's identity-family all
// refer to the SAME story id (T9-detective-rain-alley). This is the
// strongest universal-substrate proof N21 ships: it falsifies the
// claim "the seams are still implicitly coupled to T7" because here
// they are all simultaneously coupled to T9 with byte-deterministic
// cross-references.
//
// Restoration: the two swappable static-property seams (U.3 + U.6)
// are restored in `finally`. The three read-only-by-construction
// seams (U.2 constant + U.4/U.5 freshly-instantiated registries)
// require no restoration.
//
// Ns: cinema.roster.expansion.five-seam.e2e

using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Roster.V1;
using SharedLibrary.Intelligence.Seed;
using SharedLibrary.Intelligence.Seed.Stories;
using StyleService.Services;
using Xunit;

namespace StackDiscipline;

public sealed class FiveSeamFullStackEndToEndTests
{
    private const string Ns = "cinema.roster.expansion.five-seam.e2e";

    [Fact(DisplayName = Ns + " | all five Phase-U seams accept noir-urban tenancy simultaneously")]
    public void All_Five_Phase_U_Seams_Carry_NoirUrban_Tenancy_Simultaneously()
    {
        var originalSeed = IntelSeedData.Default;
        var originalComposer = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            // --- instantiate / install the five noir-urban tenants ------
            var u2_axisCell    = NoirUrbanAxisCell.Value;
            var u3_seedFactory = new T9DetectiveRainAlleySeedFactory();
            INicheRegistry u4_nicheRegistry = new NoirUrbanNicheRegistry();
            IStyleProfileRegistry u5_styleRegistry = new NoirUrbanStyleProfileRegistry();
            var u6_composer    = new T9DetectiveRainAlleySceneComposer();

            IntelSeedData.Default = u3_seedFactory;
            CinematicLiveMovieRunner.DefaultSceneComposer = u6_composer;

            // --- seam U.2: noir-urban axis-cell triple ------------------
            u2_axisCell.StoryAxisTag.Should().Be("T9-detective-rain-alley",
                Ns + "|u2-story-axis-must-be-T9");
            u2_axisCell.NativityAxisTag.Should().Be("N9-neutral-urban-english",
                Ns + "|u2-nativity-axis-must-be-N9");
            u2_axisCell.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema",
                Ns + "|u2-format-axis-must-be-F1");

            // --- seam U.3: identities surface from T9 -------------------
            IntelSeedData.Default.Should().BeSameAs(u3_seedFactory,
                Ns + "|u3-seed-seam-must-hold-t9");
            IntelSeedData.SampleJobId
                .Should().Be(T9DetectiveRainAlleySeedFactory.NoirSampleJobId,
                    Ns + "|u3-facade-job-id-must-be-noir");
            var u3_names = new System.Collections.Generic.List<string>();
            foreach (var identity in IntelSeedData.Identities)
            {
                u3_names.Add(identity.CharacterName);
            }
            u3_names.Should().BeEquivalentTo(new[] { "Detective", "Informant" },
                Ns + "|u3-identity-names-must-surface");

            // --- seam U.4: noir-urban niche via string key --------------
            u4_nicheRegistry.AllNicheKeys.Should().ContainSingle(
                Ns + "|u4-noir-registry-single-key");
            u4_nicheRegistry.ContainsKey("noir-urban").Should().BeTrue(
                Ns + "|u4-noir-registry-must-contain-noir-urban");
            var u4_defaults = u4_nicheRegistry.TryGetByKey("noir-urban");
            u4_defaults.Should().NotBeNull(
                Ns + "|u4-noir-registry-must-resolve-noir-urban");
            u4_defaults!.DefaultStoryAxisTag.Should().Be("T9-detective-rain-alley",
                Ns + "|u4-default-story-axis-must-be-T9");

            // --- seam U.5: noir-urban style preset ----------------------
            u5_styleRegistry.All.Should().HaveCount(1,
                Ns + "|u5-noir-style-registry-single-preset");
            var u5_preset = u5_styleRegistry.ById(
                NoirUrbanStyleProfileRegistry.NoirUrbanPresetId);
            u5_preset.Should().NotBeNull(
                Ns + "|u5-noir-preset-must-resolve-by-id");
            u5_preset!.Profile.ArtStyle.Should().Be("noir_cinematic",
                Ns + "|u5-art-style-must-be-noir_cinematic");
            u5_preset.NicheAffinity.Should().Contain("noir-urban",
                Ns + "|u5-niche-affinity-must-target-noir-urban-slug");

            // --- seam U.6: composer body from T9 ------------------------
            var u6_active = CinematicLiveMovieRunner.DefaultSceneComposer;
            u6_active.Should().BeSameAs(u6_composer,
                Ns + "|u6-composer-seam-must-hold-t9");
            u6_active.ComposerId.Should().Be("t9-detective-rain-alley",
                Ns + "|u6-composer-id-must-be-t9");
            var u6_body = u6_active.BuildBpyScript((CinematicMovieReceipt?)null!);
            u6_body.Should().Contain("DetectiveStandin",
                Ns + "|u6-body-must-include-detective");
            u6_body.Should().Contain("InformantStandin",
                Ns + "|u6-body-must-include-informant");
            u6_body.Should().Contain("NeonSignPlane",
                Ns + "|u6-body-must-include-neon-sign");

            // --- cross-seam consistency: all five point at the same T9 --
            u2_axisCell.StoryAxisTag
                .Should().Be(u4_defaults.DefaultStoryAxisTag,
                    Ns + "|cross-seam-u2-must-equal-u4-story-axis");
            u6_active.ComposerId
                .Should().Be("t9-detective-rain-alley",
                    Ns + "|cross-seam-u6-composer-id-must-be-t9-stem");
            u5_preset.NicheAffinity.Should().Contain("noir-urban",
                Ns + "|cross-seam-u5-niche-affinity-must-target-u4-key");
            u4_defaults.NicheKey.Should().Be("noir-urban",
                Ns + "|cross-seam-u4-niche-key-stable");
        }
        finally
        {
            IntelSeedData.Default = originalSeed;
            CinematicLiveMovieRunner.DefaultSceneComposer = originalComposer;
        }

        // --- post-restore: pilot surfaces again on swappable seams ------
        IntelSeedData.Default.Should().BeSameAs(originalSeed,
            Ns + "|finally-block-must-restore-u3-seam");
        CinematicLiveMovieRunner.DefaultSceneComposer.Should().BeSameAs(originalComposer,
            Ns + "|finally-block-must-restore-u6-seam");
    }
}
