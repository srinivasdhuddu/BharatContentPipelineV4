using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.3: asset prewarm predictor — direct + co-occurrence + recency fusion.</summary>
public class AssetPrewarmPredictorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static IngredientUsageEntry Use(string ing, Guid jobId, DateTimeOffset? at = null)
        => new(ing, jobId, at ?? Now.AddDays(-1));

    private static PendingJobIngredientLink Pend(Guid jobId, string ing)
        => new(jobId, ing);

    private static Guid J(int n) =>
        Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_history_and_pending_yields_empty_report()
    {
        var r = AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(),
            Array.Empty<PendingJobIngredientLink>(),
            Now);

        r.CandidatesConsidered.Should().Be(0);
        r.RecommendationCount.Should().Be(0);
        r.Recommendations.Should().BeEmpty();
    }

    // ─── Directly queued ───────────────────────────────────────────────

    [Fact]
    public void Directly_queued_ingredient_scores_one()
    {
        var pending = new[]
        {
            Pend(J(1), "vishnu_3d"),
        };

        var r = AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(), pending, Now);

        r.RecommendationCount.Should().Be(1);
        r.Recommendations[0].IngredientId.Should().Be("vishnu_3d");
        r.Recommendations[0].DirectlyQueued.Should().BeTrue();
        r.Recommendations[0].Score.Should().Be(1.0);
    }

    [Fact]
    public void Directly_queued_with_no_history_still_recommended()
    {
        // Brand-new ingredient never used in history — but it's pending. Must be pre-warmed.
        var pending = new[]
        {
            Pend(J(1), "newcomer_3d"),
        };

        var r = AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(), pending, Now);

        r.RecommendationCount.Should().Be(1);
        r.Recommendations[0].IngredientId.Should().Be("newcomer_3d");
        r.Recommendations[0].Score.Should().Be(1.0);
        r.Recommendations[0].RecencyCount.Should().Be(0);
    }

    // ─── Co-occurrence ─────────────────────────────────────────────────

    [Fact]
    public void Cohabitant_recommended_via_cooccurrence_when_partner_pending()
    {
        // Vishnu and Lakshmi appear together in 5 historical jobs.
        // Pending job needs Vishnu → Lakshmi should be pre-warmed via co-occurrence.
        var history = new List<IngredientUsageEntry>();
        for (var i = 0; i < 5; i++)
        {
            history.Add(Use("vishnu_3d", J(i + 100)));
            history.Add(Use("lakshmi_3d", J(i + 100)));
        }

        var pending = new[] { Pend(J(1), "vishnu_3d") };

        var policy = new AssetPrewarmPolicy(MinHistoricalAppearances: 2,
            CoOccurrenceWeight: 0.6, RecencyWeight: 0.4);

        var r = AssetPrewarmPredictor.Predict(history, pending, Now, policy);

        var lakshmi = r.Recommendations.SingleOrDefault(x => x.IngredientId == "lakshmi_3d");
        lakshmi.Should().NotBeNull();
        lakshmi!.DirectlyQueued.Should().BeFalse();
        lakshmi.CoOccurrenceJobCount.Should().Be(1); // 1 pending job whose ingredients overlap with cohabitants
        lakshmi.Score.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Cohabitant_with_no_pending_partner_does_not_get_cooccurrence_credit()
    {
        var history = new List<IngredientUsageEntry>();
        for (var i = 0; i < 5; i++)
        {
            history.Add(Use("vishnu_3d", J(i + 100)));
            history.Add(Use("lakshmi_3d", J(i + 100)));
        }
        // Pending job needs an UNRELATED ingredient
        var pending = new[] { Pend(J(1), "ganesha_3d") };

        var r = AssetPrewarmPredictor.Predict(history, pending, Now);

        var lakshmi = r.Recommendations.SingleOrDefault(x => x.IngredientId == "lakshmi_3d");
        // Lakshmi may still appear via recency, but co-occurrence count should be 0
        if (lakshmi is not null)
            lakshmi.CoOccurrenceJobCount.Should().Be(0);
    }

    // ─── Recency ───────────────────────────────────────────────────────

    [Fact]
    public void Higher_recency_beats_lower_recency_among_non_direct()
    {
        // Two ingredients, neither directly queued, no co-occurrence partners.
        // X used 5 times in window, Y used 2 times → X scores higher on recency.
        var history = new List<IngredientUsageEntry>();
        for (var i = 0; i < 5; i++)
            history.Add(Use("ingredient_X", J(i + 1)));
        for (var i = 0; i < 2; i++)
            history.Add(Use("ingredient_Y", J(i + 100)));

        var r = AssetPrewarmPredictor.Predict(
            history, Array.Empty<PendingJobIngredientLink>(), Now);

        var x = r.Recommendations.Single(p => p.IngredientId == "ingredient_X");
        var y = r.Recommendations.Single(p => p.IngredientId == "ingredient_Y");

        x.Score.Should().BeGreaterThan(y.Score);
        x.RecencyCount.Should().Be(5);
        y.RecencyCount.Should().Be(2);
    }

    [Fact]
    public void Stale_history_outside_window_is_filtered()
    {
        var fresh = Now.AddDays(-1);
        var stale = Now.AddDays(-90);
        var history = new List<IngredientUsageEntry>();
        for (var i = 0; i < 100; i++)
            history.Add(Use("stale_ing", J(i + 1), stale));
        for (var i = 0; i < 3; i++)
            history.Add(Use("fresh_ing", J(i + 200), fresh));

        var r = AssetPrewarmPredictor.Predict(
            history, Array.Empty<PendingJobIngredientLink>(), Now,
            new AssetPrewarmPolicy(RecencyWindow: TimeSpan.FromDays(7), MinHistoricalAppearances: 2));

        r.Recommendations.Select(x => x.IngredientId).Should().Contain("fresh_ing");
        r.Recommendations.Select(x => x.IngredientId).Should().NotContain("stale_ing");
    }

    [Fact]
    public void Future_dated_history_is_ignored()
    {
        var future = Now.AddDays(1);
        var history = new[] { Use("future_ing", J(1), future), Use("future_ing", J(2), future) };

        var r = AssetPrewarmPredictor.Predict(
            history, Array.Empty<PendingJobIngredientLink>(), Now);

        r.Recommendations.Should().BeEmpty();
    }

    // ─── MinHistoricalAppearances gate ─────────────────────────────────

    [Fact]
    public void Singleton_history_below_threshold_is_not_a_candidate()
    {
        var history = new[] { Use("rare_ing", J(1)) }; // only 1 appearance

        var r = AssetPrewarmPredictor.Predict(
            history, Array.Empty<PendingJobIngredientLink>(), Now,
            new AssetPrewarmPolicy(MinHistoricalAppearances: 2));

        r.RecommendationCount.Should().Be(0);
    }

    [Fact]
    public void Singleton_history_AND_directly_queued_is_still_recommended()
    {
        // Threshold gate doesn't apply to directly queued.
        var history = new[] { Use("new_ing", J(99)) };
        var pending = new[] { Pend(J(1), "new_ing") };

        var r = AssetPrewarmPredictor.Predict(history, pending, Now);

        r.Recommendations.Should().ContainSingle(x => x.IngredientId == "new_ing");
        r.Recommendations[0].Score.Should().Be(1.0);
    }

    // ─── Direct beats co-occurrence beats recency ─────────────────────

    [Fact]
    public void Direct_outranks_cooccurrence_outranks_recency()
    {
        // direct_ing — directly queued (score 1.0)
        // cohab_ing — historical cohabitant of direct_ing in 10 jobs (high co-occurrence, NO recency)
        // recent_ing — purely recent, no cohabitation (recency only)
        var history = new List<IngredientUsageEntry>();
        // Cohabitation block: direct_ing + cohab_ing in 10 STALE-recency jobs (still inside window but old)
        // Actually let's keep them recent so cohab_ing has recency=10 too.
        for (var i = 0; i < 10; i++)
        {
            history.Add(Use("direct_ing", J(i + 100)));
            history.Add(Use("cohab_ing",  J(i + 100)));
        }
        // recent_ing solo, 3 appearances
        for (var i = 0; i < 3; i++)
            history.Add(Use("recent_ing", J(i + 200)));

        // Two pending jobs — only ONE references direct_ing, the other is unrelated.
        // → cohab_ing has coFrac = 1/2 = 0.5 (cannot reach 1.0).
        var pending = new[]
        {
            Pend(J(1), "direct_ing"),
            Pend(J(2), "unrelated_ing"),
        };

        var r = AssetPrewarmPredictor.Predict(history, pending, Now,
            new AssetPrewarmPolicy(CoOccurrenceWeight: 0.6, RecencyWeight: 0.4, MinHistoricalAppearances: 2));

        var direct = r.Recommendations.Single(x => x.IngredientId == "direct_ing");
        var cohab  = r.Recommendations.Single(x => x.IngredientId == "cohab_ing");
        var recent = r.Recommendations.Single(x => x.IngredientId == "recent_ing");

        direct.Score.Should().Be(1.0);
        cohab.Score.Should().BeLessThan(1.0);
        cohab.Score.Should().BeGreaterThan(recent.Score);
    }

    // ─── Score formula ─────────────────────────────────────────────────

    [Fact]
    public void Non_direct_score_is_weighted_blend_of_cooccurrence_and_recency()
    {
        // Construct a simple deterministic case:
        //   ingredient X co-occurs with pending Y in 1 of 1 pending jobs → coFrac = 1.0
        //   ingredient X has recency 4 = max-recency-among-candidates → recFrac = 1.0
        //   weights (0.6, 0.4) → score = 0.6 + 0.4 = 1.0 (clamped)
        var history = new List<IngredientUsageEntry>();
        for (var i = 0; i < 4; i++)
        {
            history.Add(Use("X", J(i + 100)));
            history.Add(Use("Y", J(i + 100)));
        }
        var pending = new[] { Pend(J(1), "Y") };

        var r = AssetPrewarmPredictor.Predict(history, pending, Now,
            new AssetPrewarmPolicy(CoOccurrenceWeight: 0.6, RecencyWeight: 0.4, MinHistoricalAppearances: 2));

        var x = r.Recommendations.Single(c => c.IngredientId == "X");
        x.DirectlyQueued.Should().BeFalse();
        x.CoOccurrenceJobCount.Should().Be(1);
        x.RecencyCount.Should().Be(4);
        x.Score.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Score_clamped_to_one_when_weights_exceed_unity()
    {
        var history = new List<IngredientUsageEntry>();
        for (var i = 0; i < 4; i++)
        {
            history.Add(Use("X", J(i + 100)));
            history.Add(Use("Y", J(i + 100)));
        }
        var pending = new[] { Pend(J(1), "Y") };

        var r = AssetPrewarmPredictor.Predict(history, pending, Now,
            new AssetPrewarmPolicy(CoOccurrenceWeight: 1.0, RecencyWeight: 1.0, MinHistoricalAppearances: 2));

        var x = r.Recommendations.Single(c => c.IngredientId == "X");
        x.Score.Should().Be(1.0); // clamped
    }

    // ─── Ordering & cap ────────────────────────────────────────────────

    [Fact]
    public void Recommendations_ordered_by_score_desc_then_id_asc()
    {
        // All directly queued — all score 1.0 → tie-break alphabetical.
        var pending = new[]
        {
            Pend(J(1), "zeta"),
            Pend(J(1), "alpha"),
            Pend(J(1), "mike"),
        };

        var r = AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(), pending, Now);

        r.Recommendations.Select(x => x.IngredientId)
            .Should().Equal("alpha", "mike", "zeta");
    }

    [Fact]
    public void MaxRecommendations_caps_the_list()
    {
        var pending = Enumerable.Range(0, 10)
            .Select(i => Pend(J(1), $"ing_{i:D2}"))
            .ToArray();

        var r = AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(), pending, Now,
            new AssetPrewarmPolicy(MaxRecommendations: 3));

        r.RecommendationCount.Should().Be(3);
        r.CandidatesConsidered.Should().Be(10);
    }

    // ─── Zero-score filtered ───────────────────────────────────────────

    [Fact]
    public void Zero_score_candidates_filtered()
    {
        // History-only ingredient with NO pending co-occurrence and NO others to compare against.
        // recencyCount = 2, but it's the only candidate so maxRecency normalises to 1.0.
        // Actually with empty pending, coFrac=0, recFrac=1.0 → score = 0.4 (RecencyWeight). NOT zero.
        // To produce zero score: ingredient is below MinHistoricalAppearances OR has no signal.
        // Here we test a candidate that gets filtered before scoring.
        var history = new[] { Use("rare", J(1)) };

        var r = AssetPrewarmPredictor.Predict(
            history, Array.Empty<PendingJobIngredientLink>(), Now,
            new AssetPrewarmPolicy(MinHistoricalAppearances: 2));

        r.Recommendations.Should().BeEmpty();
    }

    // ─── Purity ────────────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_equal_reports()
    {
        var history = new List<IngredientUsageEntry>();
        var rng = new Random(13);
        for (var i = 0; i < 50; i++)
        {
            var id = $"ing_{rng.Next(0, 8):D2}";
            history.Add(Use(id, J(rng.Next(1, 200)), Now.AddHours(-rng.Next(1, 168))));
        }
        var pending = new[]
        {
            Pend(J(1), "ing_03"),
            Pend(J(2), "ing_05"),
        };

        var r1 = AssetPrewarmPredictor.Predict(history, pending, Now);
        var r2 = AssetPrewarmPredictor.Predict(history, pending, Now);

        r1.Recommendations.Select(x => (x.IngredientId, x.Score, x.DirectlyQueued))
            .Should().Equal(r2.Recommendations.Select(x => (x.IngredientId, x.Score, x.DirectlyQueued)));
    }

    // ─── Bigger end-to-end scenario ────────────────────────────────────

    [Fact]
    public void Realistic_mythological_pipeline_pre_warms_expected_set()
    {
        // History: many MythologicalEpic renders with (vishnu, lakshmi, garuda) bundled
        // and some unrelated NewsExplainer renders with (news_intro, news_outro).
        var history = new List<IngredientUsageEntry>();
        for (var i = 0; i < 8; i++)
        {
            var jid = J(i + 100);
            history.Add(Use("vishnu_3d", jid));
            history.Add(Use("lakshmi_3d", jid));
            history.Add(Use("garuda_3d", jid));
        }
        for (var i = 0; i < 5; i++)
        {
            var jid = J(i + 300);
            history.Add(Use("news_intro", jid));
            history.Add(Use("news_outro", jid));
        }

        // Pending: a Mythological render needs vishnu only — system should pre-warm lakshmi+garuda.
        var pending = new[] { Pend(J(1), "vishnu_3d") };

        var r = AssetPrewarmPredictor.Predict(history, pending, Now);

        var ids = r.Recommendations.Select(x => x.IngredientId).ToList();
        ids.Should().Contain("vishnu_3d"); // direct
        ids.Should().Contain("lakshmi_3d"); // co-occurrence
        ids.Should().Contain("garuda_3d");  // co-occurrence

        // News ingredients have NO pending partner → low score (no co-occurrence credit)
        var lakshmi = r.Recommendations.Single(x => x.IngredientId == "lakshmi_3d");
        var newsIntro = r.Recommendations.SingleOrDefault(x => x.IngredientId == "news_intro");
        if (newsIntro is not null)
            lakshmi.Score.Should().BeGreaterThan(newsIntro.Score);
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Null_history_throws()
    {
        var act = () => AssetPrewarmPredictor.Predict(
            null!, Array.Empty<PendingJobIngredientLink>(), Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Null_pending_throws()
    {
        var act = () => AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(), null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Zero_or_negative_RecencyWindow_throws()
    {
        var act = () => AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(),
            Array.Empty<PendingJobIngredientLink>(), Now,
            new AssetPrewarmPolicy(RecencyWindow: TimeSpan.Zero));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Zero_MaxRecommendations_throws()
    {
        var act = () => AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(),
            Array.Empty<PendingJobIngredientLink>(), Now,
            new AssetPrewarmPolicy(MaxRecommendations: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Negative_weight_throws()
    {
        var act = () => AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(),
            Array.Empty<PendingJobIngredientLink>(), Now,
            new AssetPrewarmPolicy(CoOccurrenceWeight: -0.1));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MinHistoricalAppearances_below_one_throws()
    {
        var act = () => AssetPrewarmPredictor.Predict(
            Array.Empty<IngredientUsageEntry>(),
            Array.Empty<PendingJobIngredientLink>(), Now,
            new AssetPrewarmPolicy(MinHistoricalAppearances: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Namespace lint ────────────────────────────────────────────────

    [Fact]
    public void Types_live_in_VideoLab_namespace()
    {
        typeof(AssetPrewarmPredictor).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(IngredientUsageEntry).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(PendingJobIngredientLink).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(AssetPrewarmRecommendation).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(AssetPrewarmReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
