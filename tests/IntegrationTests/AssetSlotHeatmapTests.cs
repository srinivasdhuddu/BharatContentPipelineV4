// VL.cog.slot.heatmap.tests — Innovation 5.0 test pack: AssetSlotHeatmap.
//
// Locks the contract:
//
//   1. PURE — same inputs → same output.
//   2. Empty observations → Empty report.
//   3. Singletons (count < MinAppearances) filtered out.
//   4. Blank Role / Identity silently dropped.
//   5. (Role, Identity) compared CASE-INSENSITIVELY — "Priest" + "priest"
//      collapse into one entry; canonical form is lowercase trimmed.
//   6. RANKING — DistinctJobCount desc; ties → TotalAppearances desc.
//   7. DistinctJobCount counts unique JobIds (one job × many scenes
//      with same identity = 1 distinct job, N total appearances).
//   8. MediaFormBreakdown captures every form, ordered by count desc.
//   9. TopSceneNumbers — top-K most-frequent scenes per entry.
//  10. MaxAge filters stale observations BEFORE grouping.
//  11. MaxEntriesReturned caps Entries list (top-K) but rollups span ALL.
//  12. FirstSeenUtc / LastSeenUtc bracket the entry's appearances.
//  13. Guards: MinAppearances<2, MaxEntriesReturned<1, TopSceneSlots<1,
//      null observations all throw.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class AssetSlotHeatmapTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static AssetSlotObservation Obs(
        string role,
        string identity,
        int sceneNumber = 1,
        AssetMediaForm form = AssetMediaForm.Image,
        Guid? jobId = null,
        DateTimeOffset? completedAt = null) =>
        new(
            JobId:              jobId ?? Guid.NewGuid(),
            Role:               role,
            Identity:           identity,
            MediaForm:          form,
            SceneNumber:        sceneNumber,
            JobCompletedAtUtc:  completedAt ?? Now.AddHours(-1));

    // ─── empty / trivial ──────────────────────────────────────────────

    [Fact]
    public void Compute_empty_observations_returns_empty_report()
    {
        var r = AssetSlotHeatmap.Compute(Array.Empty<AssetSlotObservation>(), Now);

        r.ObservationsConsidered.Should().Be(0);
        r.EntryCount.Should().Be(0);
        r.Entries.Should().BeEmpty();
        r.Reason.Should().Contain("nothing to heat-map");
    }

    [Fact]
    public void Compute_only_singletons_returns_zero_entries_but_records_observations()
    {
        var pop = new[]
        {
            Obs("character", "priest"),
            Obs("character", "merchant"),
            Obs("prop",      "lamp"),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.ObservationsConsidered.Should().Be(3);
        r.EntryCount.Should().Be(0);
        r.Entries.Should().BeEmpty();
        r.Reason.Should().Contain("no (Role,Identity) appeared");
    }

    [Fact]
    public void Compute_drops_blank_role_or_identity_silently()
    {
        var pop = new[]
        {
            Obs("",          "priest"),
            Obs("   ",       "priest"),
            Obs("character", ""),
            Obs("character", "  "),
            Obs("character", "priest"),
            Obs("character", "priest"),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.ObservationsConsidered.Should().Be(2,
            "blank role/identity rows are dropped before counting");
        r.EntryCount.Should().Be(1);
    }

    // ─── happy path ───────────────────────────────────────────────────

    [Fact]
    public void Compute_groups_by_role_and_identity_with_all_metrics()
    {
        var jobA = Guid.NewGuid();
        var jobB = Guid.NewGuid();
        var jobC = Guid.NewGuid();
        var pop = new[]
        {
            // priest in 3 jobs, scenes 1+2 in jobA, scene 1 in jobB and C
            Obs("character", "priest", sceneNumber: 1, jobId: jobA),
            Obs("character", "priest", sceneNumber: 2, jobId: jobA),
            Obs("character", "priest", sceneNumber: 1, jobId: jobB, form: AssetMediaForm.Model3D),
            Obs("character", "priest", sceneNumber: 1, jobId: jobC),
            // lamp in 2 jobs (A, B)
            Obs("prop", "lamp", sceneNumber: 1, jobId: jobA),
            Obs("prop", "lamp", sceneNumber: 1, jobId: jobB),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.EntryCount.Should().Be(2);
        var priest = r.Entries[0];                   // ranks first — 3 distinct jobs
        priest.Role.Should().Be("character");
        priest.Identity.Should().Be("priest");
        priest.TotalAppearances.Should().Be(4);
        priest.DistinctJobCount.Should().Be(3);
        priest.MediaFormBreakdown.Should().HaveCount(2);
        priest.MediaFormBreakdown[0].MediaForm.Should().Be(AssetMediaForm.Image);
        priest.MediaFormBreakdown[0].Count.Should().Be(3);
        priest.MediaFormBreakdown[1].MediaForm.Should().Be(AssetMediaForm.Model3D);
        priest.MediaFormBreakdown[1].Count.Should().Be(1);
        priest.TopSceneNumbers.Should().StartWith(new[] { 1 });

        var lamp = r.Entries[1];
        lamp.Identity.Should().Be("lamp");
        lamp.DistinctJobCount.Should().Be(2);
    }

    [Fact]
    public void Compute_collapses_role_identity_case_insensitively()
    {
        var pop = new[]
        {
            Obs("Character", "Priest"),
            Obs("character", "priest"),
            Obs("CHARACTER", "PRIEST"),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.EntryCount.Should().Be(1, "case variants must collapse into one entry");
        r.Entries[0].Role.Should().Be("character", "canonical form is lowercase");
        r.Entries[0].Identity.Should().Be("priest");
        r.Entries[0].TotalAppearances.Should().Be(3);
    }

    [Fact]
    public void Compute_distinct_job_count_collapses_repeated_appearances_in_same_job()
    {
        var oneJob = Guid.NewGuid();
        var pop = new[]
        {
            // same character in 5 scenes of ONE job
            Obs("character", "priest", sceneNumber: 1, jobId: oneJob),
            Obs("character", "priest", sceneNumber: 2, jobId: oneJob),
            Obs("character", "priest", sceneNumber: 3, jobId: oneJob),
            Obs("character", "priest", sceneNumber: 4, jobId: oneJob),
            Obs("character", "priest", sceneNumber: 5, jobId: oneJob),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.Entries[0].TotalAppearances.Should().Be(5);
        r.Entries[0].DistinctJobCount.Should().Be(1, "5 scenes of one job = 1 distinct job");
    }

    // ─── ranking ──────────────────────────────────────────────────────

    [Fact]
    public void Compute_ranks_by_distinct_job_count_desc_first()
    {
        // wide: 3 distinct jobs, 3 total appearances
        // deep: 1 distinct job, 5 total appearances
        // → wide should outrank deep (DistinctJobCount > TotalAppearances by design)
        var deepJob = Guid.NewGuid();
        var pop = new[]
        {
            Obs("character", "wide"),
            Obs("character", "wide"),
            Obs("character", "wide"),
            Obs("character", "deep", jobId: deepJob, sceneNumber: 1),
            Obs("character", "deep", jobId: deepJob, sceneNumber: 2),
            Obs("character", "deep", jobId: deepJob, sceneNumber: 3),
            Obs("character", "deep", jobId: deepJob, sceneNumber: 4),
            Obs("character", "deep", jobId: deepJob, sceneNumber: 5),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.Entries[0].Identity.Should().Be("wide");
        r.Entries[1].Identity.Should().Be("deep");
    }

    [Fact]
    public void Compute_breaks_distinct_job_ties_by_total_appearances_desc()
    {
        var pop = new List<AssetSlotObservation>();
        // tieA: 3 jobs × 1 scene = 3 distinct jobs, 3 total
        for (var i = 0; i < 3; i++) pop.Add(Obs("character", "tieA"));
        // tieB: 3 jobs, but jobX appears in 2 scenes → 3 distinct jobs, 4 total
        var jobX = Guid.NewGuid();
        pop.Add(Obs("character", "tieB", jobId: jobX, sceneNumber: 1));
        pop.Add(Obs("character", "tieB", jobId: jobX, sceneNumber: 2));
        pop.Add(Obs("character", "tieB"));
        pop.Add(Obs("character", "tieB"));

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.Entries[0].Identity.Should().Be("tieb", "same distinct-job count → more appearances wins");
        r.Entries[1].Identity.Should().Be("tiea");
    }

    // ─── policy levers ────────────────────────────────────────────────

    [Fact]
    public void Compute_min_appearances_filters_below_threshold()
    {
        var pop = new[]
        {
            Obs("character", "doubleA"),
            Obs("character", "doubleA"),
            Obs("character", "tripleB"),
            Obs("character", "tripleB"),
            Obs("character", "tripleB"),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now,
            new AssetSlotHeatmapPolicy(MinAppearances: 3));

        r.EntryCount.Should().Be(1);
        r.Entries.Single().Identity.Should().Be("tripleb");
    }

    [Fact]
    public void Compute_max_age_filters_stale_observations()
    {
        var pop = new[]
        {
            Obs("character", "stale", completedAt: Now.AddDays(-30)),
            Obs("character", "stale", completedAt: Now.AddDays(-29)),
            Obs("character", "fresh", completedAt: Now.AddHours(-2)),
            Obs("character", "fresh", completedAt: Now.AddHours(-1)),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now,
            new AssetSlotHeatmapPolicy(MaxAge: TimeSpan.FromDays(1)));

        r.EntryCount.Should().Be(1);
        r.Entries.Single().Identity.Should().Be("fresh");
    }

    [Fact]
    public void Compute_max_entries_returned_caps_list_but_keeps_full_rollups()
    {
        var pop = new List<AssetSlotObservation>();
        // four ingredients with descending DistinctJobCount: 4, 3, 2, 2
        for (var i = 0; i < 4; i++) pop.Add(Obs("character", "topA"));
        for (var i = 0; i < 3; i++) pop.Add(Obs("character", "topB"));
        for (var i = 0; i < 2; i++) pop.Add(Obs("character", "topC"));
        for (var i = 0; i < 2; i++) pop.Add(Obs("character", "topD"));

        var r = AssetSlotHeatmap.Compute(pop, Now,
            new AssetSlotHeatmapPolicy(MaxEntriesReturned: 2));

        r.EntryCount.Should().Be(4, "rollup count is the FULL count");
        r.Entries.Should().HaveCount(2, "Entries list is capped");
        r.Entries[0].Identity.Should().Be("topa");
        r.Entries[1].Identity.Should().Be("topb");
        r.TotalAppearancesAcrossEntries.Should().Be(4 + 3 + 2 + 2);
    }

    [Fact]
    public void Compute_top_scene_slots_caps_top_scene_list()
    {
        var pop = new List<AssetSlotObservation>();
        // priest in scene 1 × 5, scene 2 × 4, scene 3 × 3, scene 4 × 2, scene 5 × 1
        for (var i = 0; i < 5; i++) pop.Add(Obs("character", "priest", sceneNumber: 1));
        for (var i = 0; i < 4; i++) pop.Add(Obs("character", "priest", sceneNumber: 2));
        for (var i = 0; i < 3; i++) pop.Add(Obs("character", "priest", sceneNumber: 3));
        for (var i = 0; i < 2; i++) pop.Add(Obs("character", "priest", sceneNumber: 4));
        for (var i = 0; i < 1; i++) pop.Add(Obs("character", "priest", sceneNumber: 5));

        var r = AssetSlotHeatmap.Compute(pop, Now,
            new AssetSlotHeatmapPolicy(TopSceneSlots: 3));

        r.Entries[0].TopSceneNumbers.Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Compute_first_and_last_seen_bracket_appearances()
    {
        var pop = new[]
        {
            Obs("character", "priest", completedAt: Now.AddDays(-10)),
            Obs("character", "priest", completedAt: Now.AddDays(-3)),
            Obs("character", "priest", completedAt: Now.AddHours(-1)),
        };

        var r = AssetSlotHeatmap.Compute(pop, Now);

        r.Entries[0].FirstSeenUtc.Should().Be(Now.AddDays(-10));
        r.Entries[0].LastSeenUtc.Should().Be(Now.AddHours(-1));
    }

    // ─── purity ───────────────────────────────────────────────────────

    [Fact]
    public void Compute_is_pure_same_inputs_yield_same_output()
    {
        var pop = new[]
        {
            Obs("character", "priest", sceneNumber: 1),
            Obs("character", "priest", sceneNumber: 2),
            Obs("prop",      "lamp",   sceneNumber: 1),
            Obs("prop",      "lamp",   sceneNumber: 2),
        };

        var a = AssetSlotHeatmap.Compute(pop, Now);
        var b = AssetSlotHeatmap.Compute(pop, Now);

        a.EntryCount.Should().Be(b.EntryCount);
        a.TotalAppearancesAcrossEntries.Should().Be(b.TotalAppearancesAcrossEntries);
        a.Entries[0].Identity.Should().Be(b.Entries[0].Identity);
        a.Entries[0].DistinctJobCount.Should().Be(b.Entries[0].DistinctJobCount);
    }

    // ─── guards ───────────────────────────────────────────────────────

    [Fact]
    public void Compute_throws_when_observations_null()
    {
        var act = () => AssetSlotHeatmap.Compute(null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Compute_throws_when_min_appearances_below_two()
    {
        var act = () => AssetSlotHeatmap.Compute(
            Array.Empty<AssetSlotObservation>(), Now,
            new AssetSlotHeatmapPolicy(MinAppearances: 1));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Compute_throws_when_max_entries_below_one()
    {
        var act = () => AssetSlotHeatmap.Compute(
            Array.Empty<AssetSlotObservation>(), Now,
            new AssetSlotHeatmapPolicy(MaxEntriesReturned: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Compute_throws_when_top_scene_slots_below_one()
    {
        var act = () => AssetSlotHeatmap.Compute(
            Array.Empty<AssetSlotObservation>(), Now,
            new AssetSlotHeatmapPolicy(TopSceneSlots: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── lint ─────────────────────────────────────────────────────────

    [Fact]
    public void AssetSlotHeatmap_lives_in_VideoLab_namespace()
    {
        typeof(AssetSlotHeatmap).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(AssetSlotObservation).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(AssetSlotHeatmapEntry).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(AssetSlotHeatmapReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
