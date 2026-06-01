// VL.cog.upgrade.tests — Innovation 5.0b test pack: MediaFormUpgradeRecommender.
//
// Locks the contract:
//   1. PURE — same inputs → same output.
//   2. Empty entries → Empty report.
//   3. MinDistinctJobs filters below threshold.
//   4. MinDominantFormShare filters below threshold.
//   5. Defaults: Image → Model3D, StaticImage → Image.
//   6. Custom EligibleUpgrades override defaults entirely (e.g. only
//      StaticImage → Image, no Image upgrades).
//   7. Strength = dominantShare × min(distinctJobs,50)/50, capped at 1.0.
//   8. RANKING — strength desc, ties by distinct-jobs desc, ties by name.
//   9. Never recommends an upgrade for an entry whose dominant form has
//      no entry in the upgrades map (e.g. Audio, or Model3D under defaults).
//  10. MaxRecommendationsReturned caps the list (rec count is full).
//  11. Guards: null entries / MinDistinctJobs<1 / share∉[0,1] / Max<1 throw.

using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class MediaFormUpgradeRecommenderTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static AssetSlotHeatmapEntry Entry(
        string identity,
        int distinctJobs,
        params (AssetMediaForm form, int count)[] breakdown)
    {
        var total = 0;
        var bd = new List<MediaFormUsage>();
        foreach (var (form, count) in breakdown)
        {
            total += count;
            bd.Add(new MediaFormUsage(form, count));
        }
        return new AssetSlotHeatmapEntry(
            Role:               "character",
            Identity:           identity,
            TotalAppearances:   total,
            DistinctJobCount:   distinctJobs,
            FirstSeenUtc:       Now.AddDays(-30),
            LastSeenUtc:        Now,
            MediaFormBreakdown: bd,
            TopSceneNumbers:    new[] { 1 });
    }

    // ─── empty / trivial ──────────────────────────────────────────────

    [Fact]
    public void Recommend_empty_entries_returns_empty_report()
    {
        var r = MediaFormUpgradeRecommender.Recommend(Array.Empty<AssetSlotHeatmapEntry>());
        r.EntriesConsidered.Should().Be(0);
        r.RecommendationCount.Should().Be(0);
        r.Recommendations.Should().BeEmpty();
        r.Reason.Should().Contain("nothing to recommend");
    }

    [Fact]
    public void Recommend_no_eligible_entries_returns_zero_recs_with_count_preserved()
    {
        var pop = new[]
        {
            // dominant Audio — not in default upgrade map
            Entry("song", distinctJobs: 50, (AssetMediaForm.Audio, 50)),
            // 60% Image — below MinDominantFormShare default 0.8
            Entry("merchant", distinctJobs: 50, (AssetMediaForm.Image, 30), (AssetMediaForm.Model3D, 20)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);
        r.EntriesConsidered.Should().Be(2);
        r.RecommendationCount.Should().Be(0);
        r.Reason.Should().Contain("none cleared");
    }

    // ─── happy path ───────────────────────────────────────────────────

    [Fact]
    public void Recommend_flags_image_dominant_high_reuse_for_model3d_upgrade()
    {
        var pop = new[]
        {
            // 90% Image, 12 distinct jobs → strong upgrade candidate
            Entry("priest", distinctJobs: 12, (AssetMediaForm.Image, 9), (AssetMediaForm.Model3D, 1)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);

        r.RecommendationCount.Should().Be(1);
        var rec = r.Recommendations[0];
        rec.Identity.Should().Be("priest");
        rec.FromForm.Should().Be(AssetMediaForm.Image);
        rec.ToForm.Should().Be(AssetMediaForm.Model3D);
        rec.DistinctJobCount.Should().Be(12);
        rec.DominantFormShare.Should().BeApproximately(0.9, 1e-9);
        // strength = 0.9 × min(12,50)/50 = 0.9 × 0.24 = 0.216
        rec.Strength.Should().BeApproximately(0.216, 1e-9);
        rec.Reason.Should().Contain("priest");
    }

    [Fact]
    public void Recommend_default_static_image_to_image_upgrade()
    {
        var pop = new[]
        {
            Entry("backdrop", distinctJobs: 15,
                  (AssetMediaForm.StaticImage, 14),
                  (AssetMediaForm.Image, 1)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);

        r.RecommendationCount.Should().Be(1);
        r.Recommendations[0].FromForm.Should().Be(AssetMediaForm.StaticImage);
        r.Recommendations[0].ToForm.Should().Be(AssetMediaForm.Image);
    }

    // ─── policy gates ────────────────────────────────────────────────

    [Fact]
    public void Recommend_filters_below_min_distinct_jobs()
    {
        var pop = new[]
        {
            Entry("rare", distinctJobs: 5, (AssetMediaForm.Image, 10)), // 100% Image but only 5 jobs
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);
        r.RecommendationCount.Should().Be(0);

        var loose = MediaFormUpgradeRecommender.Recommend(pop,
            new MediaFormUpgradePolicy(MinDistinctJobs: 5));
        loose.RecommendationCount.Should().Be(1);
    }

    [Fact]
    public void Recommend_filters_below_min_dominant_form_share()
    {
        var pop = new[]
        {
            // 70% Image, 30% Model3D — fails default 0.8 threshold
            Entry("mixed", distinctJobs: 20, (AssetMediaForm.Image, 7), (AssetMediaForm.Model3D, 3)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);
        r.RecommendationCount.Should().Be(0);

        var lenient = MediaFormUpgradeRecommender.Recommend(pop,
            new MediaFormUpgradePolicy(MinDominantFormShare: 0.6));
        lenient.RecommendationCount.Should().Be(1);
    }

    [Fact]
    public void Recommend_skips_entries_whose_dominant_form_has_no_eligible_upgrade()
    {
        var pop = new[]
        {
            // dominant is Model3D — not in default upgrade map (no upgrade beyond 3D)
            Entry("hero3d", distinctJobs: 30, (AssetMediaForm.Model3D, 25), (AssetMediaForm.Image, 5)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);
        r.RecommendationCount.Should().Be(0);
    }

    [Fact]
    public void Recommend_honours_custom_eligible_upgrades_map()
    {
        var pop = new[]
        {
            // 90% Image, 12 distinct — would normally trigger Image → Model3D
            Entry("priest", distinctJobs: 12, (AssetMediaForm.Image, 9), (AssetMediaForm.Model3D, 1)),
        };

        // Caller disables Image upgrades for this campaign, only allows StaticImage → Image
        var custom = new Dictionary<AssetMediaForm, AssetMediaForm>
        {
            [AssetMediaForm.StaticImage] = AssetMediaForm.Image,
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop,
            new MediaFormUpgradePolicy(EligibleUpgrades: custom));

        r.RecommendationCount.Should().Be(0,
            "custom map disables Image → Model3D");
    }

    [Fact]
    public void Recommend_strength_caps_at_one_for_max_dominance_and_max_jobs()
    {
        var pop = new[]
        {
            // 100% Image, 100 distinct jobs → strength = 1.0 × 1.0 = 1.0 (capped)
            Entry("anchor", distinctJobs: 100, (AssetMediaForm.Image, 50)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);

        r.Recommendations[0].Strength.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── ranking ──────────────────────────────────────────────────────

    [Fact]
    public void Recommend_ranks_by_strength_desc_then_distinct_jobs_desc()
    {
        var pop = new[]
        {
            // strength = 0.85 × 0.20 = 0.170
            Entry("alpha", distinctJobs: 10, (AssetMediaForm.Image, 17), (AssetMediaForm.Model3D, 3)),
            // strength = 1.0 × 0.30 = 0.300 → wins
            Entry("bravo", distinctJobs: 15, (AssetMediaForm.Image, 15)),
            // strength = 1.0 × 0.20 = 0.200
            Entry("charlie", distinctJobs: 10, (AssetMediaForm.Image, 10)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop);

        r.Recommendations[0].Identity.Should().Be("bravo");
        r.Recommendations[1].Identity.Should().Be("charlie");
        r.Recommendations[2].Identity.Should().Be("alpha");
    }

    [Fact]
    public void Recommend_max_returned_caps_list_but_keeps_full_count()
    {
        var pop = new[]
        {
            Entry("a1", distinctJobs: 10, (AssetMediaForm.Image, 10)),
            Entry("a2", distinctJobs: 11, (AssetMediaForm.Image, 11)),
            Entry("a3", distinctJobs: 12, (AssetMediaForm.Image, 12)),
        };

        var r = MediaFormUpgradeRecommender.Recommend(pop,
            new MediaFormUpgradePolicy(MaxRecommendationsReturned: 2));

        r.RecommendationCount.Should().Be(3, "rollup count is the FULL count");
        r.Recommendations.Should().HaveCount(2, "list is capped");
        r.Recommendations[0].Identity.Should().Be("a3");
        r.Recommendations[1].Identity.Should().Be("a2");
    }

    // ─── purity ───────────────────────────────────────────────────────

    [Fact]
    public void Recommend_is_pure_same_inputs_yield_same_output()
    {
        var pop = new[]
        {
            Entry("priest", distinctJobs: 12, (AssetMediaForm.Image, 9), (AssetMediaForm.Model3D, 1)),
            Entry("lamp",   distinctJobs: 18, (AssetMediaForm.Image, 16), (AssetMediaForm.Model3D, 2)),
        };

        var a = MediaFormUpgradeRecommender.Recommend(pop);
        var b = MediaFormUpgradeRecommender.Recommend(pop);

        a.RecommendationCount.Should().Be(b.RecommendationCount);
        a.Recommendations[0].Identity.Should().Be(b.Recommendations[0].Identity);
        a.Recommendations[0].Strength.Should().Be(b.Recommendations[0].Strength);
    }

    // ─── guards ───────────────────────────────────────────────────────

    [Fact]
    public void Recommend_throws_when_entries_null()
    {
        var act = () => MediaFormUpgradeRecommender.Recommend(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Recommend_throws_when_min_distinct_jobs_below_one()
    {
        var act = () => MediaFormUpgradeRecommender.Recommend(
            Array.Empty<AssetSlotHeatmapEntry>(),
            new MediaFormUpgradePolicy(MinDistinctJobs: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Recommend_throws_when_share_out_of_range()
    {
        var actHi = () => MediaFormUpgradeRecommender.Recommend(
            Array.Empty<AssetSlotHeatmapEntry>(),
            new MediaFormUpgradePolicy(MinDominantFormShare: 1.5));
        actHi.Should().Throw<ArgumentOutOfRangeException>();

        var actLo = () => MediaFormUpgradeRecommender.Recommend(
            Array.Empty<AssetSlotHeatmapEntry>(),
            new MediaFormUpgradePolicy(MinDominantFormShare: -0.1));
        actLo.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Recommend_throws_when_max_returned_below_one()
    {
        var act = () => MediaFormUpgradeRecommender.Recommend(
            Array.Empty<AssetSlotHeatmapEntry>(),
            new MediaFormUpgradePolicy(MaxRecommendationsReturned: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── lint ─────────────────────────────────────────────────────────

    [Fact]
    public void MediaFormUpgradeRecommender_lives_in_VideoLab_namespace()
    {
        typeof(MediaFormUpgradeRecommender).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(MediaFormUpgradeRecommendation).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(MediaFormUpgradeReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        MediaFormUpgradeRecommender.DefaultUpgrades
            .Should().ContainKey(AssetMediaForm.Image)
            .WhoseValue.Should().Be(AssetMediaForm.Model3D);
        MediaFormUpgradeRecommender.DefaultUpgrades
            .Should().ContainKey(AssetMediaForm.StaticImage)
            .WhoseValue.Should().Be(AssetMediaForm.Image);
    }
}
