// Bharat Cinema OS · N23 Wave N23.4 — Six-of-six universal-substrate
// seam end-to-end with the sci-fi corridor THIRD tenancy.
//
// Extends the N21 five-seam e2e with the U.7 (nativity-vocab) seam
// and proves all SIX universal-substrate seams accept a third
// fully-independent tenant (T14 sci-fi corridor breach) at the
// same time:
//
//   - U.2 / AxisCell             : SciFiCorridorAxisCell.Value
//   - U.3 / IIntelSeed           : IntelSeedData.Default swapped to T14
//   - U.4 / INicheRegistry       : SciFiCorridorNicheRegistry
//   - U.5 / IStyleProfileRegistry: SciFiCorridorStyleProfileRegistry
//   - U.6 / ISceneComposer       : CinematicLiveMovieRunner
//                                  .DefaultSceneComposer swapped to T14
//   - U.7 / INativityVocabularyRegistry + HeuristicNativityGuard
//          : new HeuristicNativityGuard(new SciFiCorridorNativityVocabularyRegistry())
//
// Cross-seam consistency: axis-cell story tag == niche defaults
// story-axis == composer id stem == T14-scifi-corridor-breach;
// nativity slug "neutral_corridor_english" is the single slug both
// the U.2 nativity axis tag refers to and the U.7 registry resolves.
//
// Restoration: U.3 + U.6 static-property seams restored in finally;
// U.2 read-only constant, U.4/U.5/U.7 freshly-instantiated, all
// require no restoration.
//
// Ns: cinema.roster.expansion.six-seam.e2e

using AssetFactoryService.Services;
using AssetFactoryService.Services.Generators;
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

namespace IntegrationTests;

public sealed class SixSeamThreeTenantEndToEndTests
{
    private const string Ns = "cinema.roster.expansion.six-seam.e2e";

    [Fact(DisplayName = Ns + " | all six universal-substrate seams accept sci-fi corridor tenancy simultaneously")]
    public void All_Six_Seams_Carry_SciFiCorridor_Tenancy_Simultaneously()
    {
        var originalSeed = IntelSeedData.Default;
        var originalComposer = CinematicLiveMovieRunner.DefaultSceneComposer;
        try
        {
            // --- instantiate / install six sci-fi-corridor tenants ------
            var u2_axisCell      = SciFiCorridorAxisCell.Value;
            var u3_seedFactory   = new T14SciFiCorridorBreachSeedFactory();
            INicheRegistry u4_niche = new SciFiCorridorNicheRegistry();
            IStyleProfileRegistry u5_style = new SciFiCorridorStyleProfileRegistry();
            var u6_composer      = new T14SciFiCorridorBreachSceneComposer();
            INativityVocabularyRegistry u7_vocab = new SciFiCorridorNativityVocabularyRegistry();
            INativityGuard u7_guard = new HeuristicNativityGuard(u7_vocab);

            IntelSeedData.Default = u3_seedFactory;
            CinematicLiveMovieRunner.DefaultSceneComposer = u6_composer;

            // --- seam U.2 ------------------------------------------------
            u2_axisCell.StoryAxisTag.Should().Be("T14-scifi-corridor-breach",
                Ns + "|u2-story-axis-must-be-T14");
            u2_axisCell.NativityAxisTag.Should().Be("N14-neutral-corridor-english",
                Ns + "|u2-nativity-axis-must-be-N14");
            u2_axisCell.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema",
                Ns + "|u2-format-axis-must-be-F1");

            // --- seam U.3 ------------------------------------------------
            IntelSeedData.Default.Should().BeSameAs(u3_seedFactory,
                Ns + "|u3-seed-seam-must-hold-t14");
            IntelSeedData.SampleJobId
                .Should().Be(T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId,
                    Ns + "|u3-facade-job-id-must-be-scifi");
            var u3_names = new System.Collections.Generic.List<string>();
            foreach (var identity in IntelSeedData.Identities)
            {
                u3_names.Add(identity.CharacterName);
            }
            u3_names.Should().BeEquivalentTo(new[] { "Engineer", "Drone" },
                Ns + "|u3-identity-names-must-surface");

            // --- seam U.4 ------------------------------------------------
            u4_niche.AllNicheKeys.Should().ContainSingle(
                Ns + "|u4-scifi-registry-single-key");
            u4_niche.ContainsKey("scifi-corridor").Should().BeTrue(
                Ns + "|u4-scifi-registry-must-contain-scifi-corridor");
            var u4_defaults = u4_niche.TryGetByKey("scifi-corridor");
            u4_defaults.Should().NotBeNull(
                Ns + "|u4-scifi-registry-must-resolve-scifi-corridor");
            u4_defaults!.DefaultStoryAxisTag.Should().Be("T14-scifi-corridor-breach",
                Ns + "|u4-default-story-axis-must-be-T14");

            // --- seam U.5 ------------------------------------------------
            u5_style.All.Should().HaveCount(1,
                Ns + "|u5-scifi-style-registry-single-preset");
            var u5_preset = u5_style.ById(
                SciFiCorridorStyleProfileRegistry.SciFiCorridorPresetId);
            u5_preset.Should().NotBeNull(
                Ns + "|u5-scifi-preset-must-resolve-by-id");
            u5_preset!.Profile.ArtStyle.Should().Be("scifi_industrial",
                Ns + "|u5-art-style-must-be-scifi_industrial");
            u5_preset.NicheAffinity.Should().Contain("scifi-corridor",
                Ns + "|u5-niche-affinity-must-target-scifi-slug");

            // --- seam U.6 ------------------------------------------------
            var u6_active = CinematicLiveMovieRunner.DefaultSceneComposer;
            u6_active.Should().BeSameAs(u6_composer,
                Ns + "|u6-composer-seam-must-hold-t14");
            u6_active.ComposerId.Should().Be("t14-scifi-corridor-breach",
                Ns + "|u6-composer-id-must-be-t14");
            var u6_body = u6_active.BuildBpyScript((CinematicMovieReceipt?)null!);
            u6_body.Should().Contain("CorridorFloor",
                Ns + "|u6-body-must-include-corridor");
            u6_body.Should().Contain("EngineerStandin",
                Ns + "|u6-body-must-include-engineer");
            u6_body.Should().Contain("DroneStandin",
                Ns + "|u6-body-must-include-drone");

            // --- seam U.7: nativity-vocab end-to-end through guard ------
            u7_vocab.AllNativitySlugs.Should().BeEquivalentTo(
                new[] { "neutral_corridor_english" },
                Ns + "|u7-vocab-slugs-stable");

            var sciReq = new FactoryRequest(
                PlanItemId: "plan:scifi-engineer",
                Category: "character",
                Name: "engineer",
                Behavior: null,
                Nativity: "neutral_corridor_english",
                Tags: new[] { "engineer", "corridor", "console", "drone" },
                Style: null);
            var fake = new GeneratorOutput("image/png", new byte[] { 1, 2, 3 }, "hash", 1L);
            var sciA = u7_guard.Assess(sciReq, fake);
            sciA.Pass.Should().BeTrue(
                Ns + "|u7-guard-must-pass-scifi-asset");
            sciA.Score.Should().BeGreaterOrEqualTo(u7_guard.Threshold,
                Ns + "|u7-guard-score-meets-threshold");

            // --- cross-seam consistency: U.2 nativity tag <-> U.7 slug --
            u2_axisCell.NativityAxisTag.Should().EndWith("neutral-corridor-english",
                Ns + "|cross-seam-u2-nativity-tag-matches-u7-slug-stem");
            u7_vocab.TryGetLexicon("neutral_corridor_english", out var lex).Should().BeTrue(
                Ns + "|cross-seam-u7-vocab-resolves-slug");
            lex!.Should().Contain("corridor",
                Ns + "|cross-seam-u7-vocab-has-corridor-token");

            // --- cross-seam consistency: U.2 story <-> U.4 default ------
            u2_axisCell.StoryAxisTag
                .Should().Be(u4_defaults.DefaultStoryAxisTag,
                    Ns + "|cross-seam-u2-must-equal-u4-story-axis");
            u4_defaults.NicheKey.Should().Be("scifi-corridor",
                Ns + "|cross-seam-u4-niche-key-stable");
        }
        finally
        {
            IntelSeedData.Default = originalSeed;
            CinematicLiveMovieRunner.DefaultSceneComposer = originalComposer;
        }

        IntelSeedData.Default.Should().BeSameAs(originalSeed,
            Ns + "|finally-block-must-restore-u3-seam");
        CinematicLiveMovieRunner.DefaultSceneComposer.Should().BeSameAs(originalComposer,
            Ns + "|finally-block-must-restore-u6-seam");
    }
}
