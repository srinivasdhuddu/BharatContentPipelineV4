using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RecommendationConsolidatorTests
{
    private static PolicyMutationRecommendation Rec(string knob, double mult,
        MutationDirection dir = MutationDirection.Increase,
        RecommendationUrgency urgency = RecommendationUrgency.Recommended)
        => new(knob, dir, mult, urgency, "rationale", "axis", 1);

    [Fact]
    public void Null_input_throws()
        => Assert.Throws<ArgumentNullException>(() => RecommendationConsolidator.Consolidate(null!));

    [Fact]
    public void Empty_input_yields_empty_output()
    {
        var r = RecommendationConsolidator.Consolidate(Array.Empty<PolicyMutationRecommendation>());
        Assert.Empty(r.Consolidated);
        Assert.Equal(0, r.InputCount);
    }

    [Fact]
    public void Single_recommendation_passes_through()
    {
        var r = RecommendationConsolidator.Consolidate(new[] { Rec("BudgetMs", 1.20) });
        Assert.Single(r.Consolidated);
        Assert.Equal(1.20, r.Consolidated[0].GeometricMeanMultiplier, precision: 5);
        Assert.Equal(MutationDirection.Increase, r.Consolidated[0].NetDirection);
        Assert.False(r.Consolidated[0].HasDirectionalConflict);
    }

    [Fact]
    public void Same_knob_recommendations_merge_via_geometric_mean()
    {
        // gm(1.20, 1.20) = 1.20 ; gm(1.20, 1.10) = sqrt(1.32) ≈ 1.1489
        var r = RecommendationConsolidator.Consolidate(new[] {
            Rec("BudgetMs", 1.20), Rec("BudgetMs", 1.10) });
        Assert.Single(r.Consolidated);
        Assert.Equal(2, r.Consolidated[0].InputCount);
        Assert.Equal(Math.Sqrt(1.32), r.Consolidated[0].GeometricMeanMultiplier, precision: 4);
    }

    [Fact]
    public void Different_knobs_do_not_merge()
    {
        var r = RecommendationConsolidator.Consolidate(new[] {
            Rec("BudgetMs", 1.20),
            Rec("PadCoefficient", 0.80, MutationDirection.Decrease),
        });
        Assert.Equal(2, r.Consolidated.Count);
    }

    [Fact]
    public void Conflicting_directions_marked_and_counted()
    {
        var r = RecommendationConsolidator.Consolidate(new[] {
            Rec("BudgetMs", 1.20, MutationDirection.Increase),
            Rec("BudgetMs", 0.80, MutationDirection.Decrease),
        });
        Assert.Single(r.Consolidated);
        Assert.True(r.Consolidated[0].HasDirectionalConflict);
        Assert.Equal(1, r.ConflictCount);
        Assert.Contains("conflict", r.Consolidated[0].Rationale, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Highest_urgency_wins_in_merged_row()
    {
        var r = RecommendationConsolidator.Consolidate(new[] {
            Rec("BudgetMs", 1.20, urgency: RecommendationUrgency.Advisory),
            Rec("BudgetMs", 1.30, urgency: RecommendationUrgency.Urgent),
            Rec("BudgetMs", 1.10, urgency: RecommendationUrgency.Recommended),
        });
        Assert.Equal(RecommendationUrgency.Urgent, r.Consolidated[0].Urgency);
    }

    [Fact]
    public void Geometric_mean_of_unity_yields_hold()
    {
        var r = RecommendationConsolidator.Consolidate(new[] {
            Rec("BudgetMs", 1.0, MutationDirection.Hold),
        });
        Assert.Equal(MutationDirection.Hold, r.Consolidated[0].NetDirection);
    }

    [Fact]
    public void Output_sorted_by_knob_name()
    {
        var r = RecommendationConsolidator.Consolidate(new[] {
            Rec("ZetaKnob", 1.1),
            Rec("AlphaKnob", 1.1),
            Rec("MidKnob", 1.1),
        });
        Assert.Equal(new[] { "AlphaKnob", "MidKnob", "ZetaKnob" },
            r.Consolidated.Select(c => c.Knob).ToArray());
    }

    [Fact]
    public void Reason_carries_namespace_and_counts()
    {
        var r = RecommendationConsolidator.Consolidate(new[] {
            Rec("BudgetMs", 1.2), Rec("BudgetMs", 1.1) });
        Assert.Contains("VL.cog.consolidate", r.Reason);
        Assert.Contains("in=2", r.Reason);
        Assert.Contains("out=1", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] {
            Rec("BudgetMs", 1.2), Rec("BudgetMs", 1.1),
            Rec("PadCoefficient", 0.9, MutationDirection.Decrease),
        };
        var a = RecommendationConsolidator.Consolidate(input);
        var b = RecommendationConsolidator.Consolidate(input);
        Assert.Equal(a.Consolidated.Select(c => c.GeometricMeanMultiplier),
                     b.Consolidated.Select(c => c.GeometricMeanMultiplier));
    }
}
