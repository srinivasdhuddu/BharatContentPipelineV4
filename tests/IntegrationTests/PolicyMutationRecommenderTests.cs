using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8f — Policy Mutation Recommender locked properties.
/// SIXTEENTH FUSION. Maps coherence findings + stress fragility into ranked recommendations.
/// </summary>
public class PolicyMutationRecommenderTests
{
    private static CoherenceReport CleanCoherence() =>
        new(
            Findings: Array.Empty<CoherenceFinding>(),
            OverallSeverity: CoherenceSeverity.Ok,
            OkCount: 5, WarnCount: 0, CriticalCount: 0,
            Reason: "clean", AppliedPolicy: CoherencePolicy.Default);

    private static CoherenceReport CoherenceWith(params (string axis, CoherenceSeverity sev, int evidence)[] rows) =>
        new(
            Findings: rows.Select(r => new CoherenceFinding(
                r.axis, r.sev, "x",
                Enumerable.Range(0, r.evidence).Select(i => $"id{i}").ToList<string>(),
                "p")).ToList<CoherenceFinding>(),
            OverallSeverity: rows.Select(r => r.sev).DefaultIfEmpty(CoherenceSeverity.Ok).Max(),
            OkCount: 0,
            WarnCount: rows.Count(r => r.sev == CoherenceSeverity.Warn),
            CriticalCount: rows.Count(r => r.sev == CoherenceSeverity.Critical),
            Reason: "mix", AppliedPolicy: CoherencePolicy.Default);

    private static StressTestReport NonMonotonicStress(StressKnob knob, int inversions) =>
        new(
            Knob: knob, Metric: StressMetric.SelectedJobCount,
            IsMonotonic: false, IsStrictlyMonotonic: false,
            IsNonDecreasing: false, IsNonIncreasing: false,
            InversionCount: inversions, MaxStepDelta: 5,
            Steps: Array.Empty<StressStep>(),
            Reason: "synthetic", AppliedPolicy: StressTestPolicy.Default);

    [Fact]
    public void Null_coherence_throws()
        => Assert.Throws<ArgumentNullException>(() => PolicyMutationRecommender.Recommend(null!));

    [Fact]
    public void Policy_validates_step_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyMutationPolicy(DefaultStepSize: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyMutationPolicy(DefaultStepSize: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyMutationPolicy(DefaultStepSize: 1.5));
    }

    [Fact]
    public void Policy_validates_max_recommendations_at_least_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyMutationPolicy(MaxRecommendations: 0));
    }

    [Fact]
    public void Clean_coherence_yields_no_recommendations()
    {
        var r = PolicyMutationRecommender.Recommend(CleanCoherence());
        Assert.Empty(r.Recommendations);
        Assert.Equal(0, r.UrgentCount);
        Assert.Equal(0, r.AdvisoryCount);
    }

    [Fact]
    public void Critical_finding_emits_urgent_recommendation()
    {
        var r = PolicyMutationRecommender.Recommend(
            CoherenceWith(("fast-lane-implies-selected", CoherenceSeverity.Critical, 2)));
        Assert.Single(r.Recommendations);
        Assert.Equal(RecommendationUrgency.Urgent, r.Recommendations[0].Urgency);
        Assert.Equal(1, r.UrgentCount);
        Assert.Equal(MutationDirection.Increase, r.Recommendations[0].Direction);
    }

    [Fact]
    public void Warn_finding_emits_recommended_urgency()
    {
        var r = PolicyMutationRecommender.Recommend(
            CoherenceWith(("hot-lane-cache-coverage", CoherenceSeverity.Warn, 1)));
        Assert.Single(r.Recommendations);
        Assert.Equal(RecommendationUrgency.Recommended, r.Recommendations[0].Urgency);
    }

    [Fact]
    public void Each_known_axis_maps_to_a_knob()
    {
        var coh = CoherenceWith(
            ("hot-lane-subset-of-fast-lane", CoherenceSeverity.Critical, 1),
            ("fast-lane-implies-selected", CoherenceSeverity.Critical, 1),
            ("hot-lane-cache-coverage", CoherenceSeverity.Critical, 1),
            ("top-rank-consistency", CoherenceSeverity.Critical, 1),
            ("eviction-pressure", CoherenceSeverity.Warn, 1));

        var r = PolicyMutationRecommender.Recommend(coh);
        Assert.Equal(5, r.Recommendations.Count);
        Assert.All(r.Recommendations, rec => Assert.False(string.IsNullOrEmpty(rec.Knob)));
    }

    [Fact]
    public void Unknown_axis_is_silently_ignored()
    {
        var r = PolicyMutationRecommender.Recommend(
            CoherenceWith(("unknown-axis", CoherenceSeverity.Critical, 1)));
        Assert.Empty(r.Recommendations);
    }

    [Fact]
    public void Suggested_multiplier_uses_default_step_size()
    {
        var policy = new PolicyMutationPolicy(DefaultStepSize: 0.30);
        var r = PolicyMutationRecommender.Recommend(
            CoherenceWith(("fast-lane-implies-selected", CoherenceSeverity.Critical, 1)),
            null, policy);
        Assert.Equal(1.30, r.Recommendations[0].SuggestedMultiplier, precision: 5);
    }

    [Fact]
    public void Decrease_direction_yields_below_unity_multiplier()
    {
        var r = PolicyMutationRecommender.Recommend(
            CoherenceWith(("top-rank-consistency", CoherenceSeverity.Warn, 1)));
        Assert.Equal(MutationDirection.Decrease, r.Recommendations[0].Direction);
        Assert.True(r.Recommendations[0].SuggestedMultiplier < 1.0);
    }

    [Fact]
    public void Stress_inversion_alone_emits_advisory_hold()
    {
        var stress = NonMonotonicStress(StressKnob.PadCoefficient, 2);
        var r = PolicyMutationRecommender.Recommend(CleanCoherence(), new[] { stress });
        Assert.Single(r.Recommendations);
        Assert.Equal(RecommendationUrgency.Advisory, r.Recommendations[0].Urgency);
        Assert.Equal(MutationDirection.Hold, r.Recommendations[0].Direction);
        Assert.Equal(1.0, r.Recommendations[0].SuggestedMultiplier);
        Assert.Equal(1, r.AdvisoryCount);
    }

    [Fact]
    public void Stress_inversion_escalates_existing_warn_to_urgent()
    {
        // top-rank-consistency maps to PadCoefficient knob; matching stress inversion
        // for PadCoefficient should escalate that Recommended → Urgent.
        var coh = CoherenceWith(("top-rank-consistency", CoherenceSeverity.Warn, 1));
        var stress = NonMonotonicStress(StressKnob.PadCoefficient, 1);
        var r = PolicyMutationRecommender.Recommend(coh, new[] { stress });

        Assert.Single(r.Recommendations);
        Assert.Equal(RecommendationUrgency.Urgent, r.Recommendations[0].Urgency);
    }

    [Fact]
    public void Ranked_urgent_first_then_recommended_then_advisory()
    {
        var coh = CoherenceWith(
            ("hot-lane-cache-coverage", CoherenceSeverity.Warn, 1),    // Recommended
            ("fast-lane-implies-selected", CoherenceSeverity.Critical, 1)); // Urgent
        var stress = NonMonotonicStress(StressKnob.JaccardThreshold, 1); // Advisory

        var r = PolicyMutationRecommender.Recommend(coh, new[] { stress });

        Assert.Equal(3, r.Recommendations.Count);
        Assert.Equal(RecommendationUrgency.Urgent, r.Recommendations[0].Urgency);
        Assert.Equal(RecommendationUrgency.Recommended, r.Recommendations[1].Urgency);
        Assert.Equal(RecommendationUrgency.Advisory, r.Recommendations[2].Urgency);
    }

    [Fact]
    public void MaxRecommendations_caps_output()
    {
        var coh = CoherenceWith(
            ("hot-lane-subset-of-fast-lane", CoherenceSeverity.Critical, 5),
            ("fast-lane-implies-selected", CoherenceSeverity.Critical, 4),
            ("hot-lane-cache-coverage", CoherenceSeverity.Critical, 3),
            ("top-rank-consistency", CoherenceSeverity.Critical, 2));

        var r = PolicyMutationRecommender.Recommend(coh, null,
            new PolicyMutationPolicy(MaxRecommendations: 2));
        Assert.Equal(2, r.Recommendations.Count);
        // Highest evidence should win the tie.
        Assert.Equal(5, r.Recommendations[0].EvidenceCount);
        Assert.Equal(4, r.Recommendations[1].EvidenceCount);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = PolicyMutationRecommender.Recommend(CleanCoherence());
        Assert.Same(PolicyMutationPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace_and_counts()
    {
        var r = PolicyMutationRecommender.Recommend(
            CoherenceWith(("fast-lane-implies-selected", CoherenceSeverity.Critical, 1)));
        Assert.Contains("VL.cog.prescribe", r.Reason);
        Assert.Contains("urgent=1", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var coh = CoherenceWith(
            ("fast-lane-implies-selected", CoherenceSeverity.Critical, 2),
            ("hot-lane-cache-coverage", CoherenceSeverity.Warn, 1));
        var a = PolicyMutationRecommender.Recommend(coh);
        var b = PolicyMutationRecommender.Recommend(coh);
        Assert.Equal(a.Recommendations.Select(r => r.Knob), b.Recommendations.Select(r => r.Knob));
        Assert.Equal(a.Recommendations.Select(r => r.Urgency), b.Recommendations.Select(r => r.Urgency));
    }
}
