// Bharat Cinema OS · Tier 2.10 · AudienceTwin lock gate.
//
// 12 facts. 3 ungated structural pins (G-AT-1/2/3). Rest gated on
// RUN_PHASE_E_AUDIENCE_TWIN_LOCK=1.
//
// Pins the compile-time-only Audience Subconscious Twin contract:
// projection bounds, determinism, empty-field handling, sign
// invariants, and Law-6 honesty (no `viewer-telemetry` literals in
// the projector source).
//
// Reason-trace Ns = "cinema.reflect.twin.lock".

namespace StackDiscipline.AudienceTwinLock;

using System;
using System.Collections.Immutable;
using System.IO;
using CinemaOS.Field;
using CinemaOS.Reflect;
using FluentAssertions;
using Xunit;

public sealed class PhaseEAudienceTwinLockGate
{
    public const string Ns      = "cinema.reflect.twin.lock";
    public const string EnvFlag = "RUN_PHASE_E_AUDIENCE_TWIN_LOCK";

    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static EmotionalField FieldWith(ImmutableArray<double> channels)
    {
        var cell = new FieldCell("cell-0", channels);
        return new EmotionalField(
            TimestampUtc: FixedUtc,
            Cells:        ImmutableArray.Create(cell),
            Decay:        0.5,
            Propagation:  0.1);
    }

    private static ImmutableArray<double> Channels(
        double fear = 0, double hope = 0, double tension = 0, double grief = 0,
        double wonder = 0, double joy = 0, double anger = 0, double calm = 0)
    {
        var arr = new double[8];
        arr[(int)FieldAxis.Fear]    = fear;
        arr[(int)FieldAxis.Hope]    = hope;
        arr[(int)FieldAxis.Tension] = tension;
        arr[(int)FieldAxis.Grief]   = grief;
        arr[(int)FieldAxis.Wonder]  = wonder;
        arr[(int)FieldAxis.Joy]     = joy;
        arr[(int)FieldAxis.Anger]   = anger;
        arr[(int)FieldAxis.Calm]    = calm;
        return ImmutableArray.Create(arr);
    }

    private static EmotionalField EmptyField() =>
        new(FixedUtc, ImmutableArray<FieldCell>.Empty, 0.5, 0.1);

    // ── Ungated structural pins ─────────────────────

    [Fact]
    public void G_AT_1_field_axis_count_is_eight()
    {
        Enum.GetValues(typeof(FieldAxis)).Length
            .Should().Be(8, Reason("field-axis-count-drift"));
    }

    [Fact]
    public void G_AT_2_audience_twin_projection_record_shape_pinned()
    {
        // Compile-time/structural: the record must accept the four
        // canonical fields. Construct one and read them back.
        var p = new AudienceTwinProjection(
            Valence: 0.0, Arousal: 0.0, PredictedResonance: 0.0,
            Reason: "fixture");
        p.Valence            .Should().Be(0.0);
        p.Arousal            .Should().Be(0.0);
        p.PredictedResonance .Should().Be(0.0);
        p.Reason             .Should().Be("fixture", Reason("projection-shape-drift"));
    }

    [Fact]
    public void G_AT_3_projector_source_has_no_live_telemetry_literal()
    {
        // Static text scan of the compile-time-only projector — no
        // live-audience-telemetry strings allowed (Law 6 / hard
        // exclusion category live-audience-telemetry).
        var path = ResolveProjectorSource();
        var src  = File.ReadAllText(path);
        foreach (var banned in new[] { "viewer-telemetry", "live-audience-telemetry", "real-viewer-signal" })
            src.ToLowerInvariant().Contains(banned)
                .Should().BeFalse(Reason($"projector-contains-banned-literal|{banned}"));
    }

    // ── Env-gated facts ─────────────────────────────

    [Fact]
    public void G_AT_4_empty_field_projects_zeros()
    {
        if (!Active) return;
        var p = AudienceTwin.Project(EmptyField());
        p.Valence            .Should().Be(0.0, Reason("empty-valence-not-zero"));
        p.Arousal            .Should().Be(0.0, Reason("empty-arousal-not-zero"));
        p.PredictedResonance .Should().Be(0.0, Reason("empty-resonance-not-zero"));
        p.Reason             .Should().Contain("cinema.reflect.twin", Reason("ns-not-echoed"));
    }

    [Fact]
    public void G_AT_5_valence_bounded_to_unit_interval()
    {
        if (!Active) return;
        // All positive max: hope+joy+calm+wonder = 4 → after /n=1 clamped to 1.0.
        var p = AudienceTwin.Project(FieldWith(Channels(hope: 1, joy: 1, calm: 1, wonder: 1)));
        p.Valence.Should().BeInRange(-1.0, 1.0, Reason("valence-out-of-bounds"));
        p.Valence.Should().Be(1.0, Reason("max-positive-valence-not-saturated"));
    }

    [Fact]
    public void G_AT_6_max_negative_valence_clamps_to_minus_one()
    {
        if (!Active) return;
        var p = AudienceTwin.Project(FieldWith(Channels(fear: 1, grief: 1, anger: 1, tension: 1)));
        p.Valence.Should().Be(-1.0, Reason("max-negative-valence-not-saturated"));
    }

    [Fact]
    public void G_AT_7_arousal_bounded_to_unit_interval()
    {
        if (!Active) return;
        var p = AudienceTwin.Project(FieldWith(Channels(anger: 1, fear: 1, joy: 1, tension: 1)));
        p.Arousal.Should().BeInRange(0.0, 1.0, Reason("arousal-out-of-bounds"));
        p.Arousal.Should().Be(1.0, Reason("max-arousal-not-saturated"));
    }

    [Fact]
    public void G_AT_8_resonance_equals_abs_valence_times_arousal_when_in_bounds()
    {
        if (!Active) return;
        // Mid-range field: hope=0.5, fear=0.25 → val = 0.25; arousal = (anger+fear+joy+tension)/n.
        var p = AudienceTwin.Project(FieldWith(Channels(hope: 0.5, fear: 0.25, anger: 0.10, joy: 0.10)));
        var expected = Math.Abs(p.Valence) * p.Arousal;
        if (expected > 1.0) expected = 1.0;
        if (expected < 0.0) expected = 0.0;
        p.PredictedResonance.Should().BeApproximately(expected, 1e-9,
            Reason("resonance-formula-drift"));
    }

    [Fact]
    public void G_AT_9_same_field_same_projection_determinism()
    {
        if (!Active) return;
        var f = FieldWith(Channels(hope: 0.6, joy: 0.2, fear: 0.1));
        var p1 = AudienceTwin.Project(f);
        var p2 = AudienceTwin.Project(f);
        p1.Valence            .Should().Be(p2.Valence,            Reason("valence-non-deterministic"));
        p1.Arousal            .Should().Be(p2.Arousal,            Reason("arousal-non-deterministic"));
        p1.PredictedResonance .Should().Be(p2.PredictedResonance, Reason("resonance-non-deterministic"));
    }

    [Fact]
    public void G_AT_10_positive_heavy_field_yields_positive_valence()
    {
        if (!Active) return;
        var p = AudienceTwin.Project(FieldWith(Channels(hope: 0.8, joy: 0.6, fear: 0.1)));
        p.Valence.Should().BeGreaterThan(0.0, Reason("positive-heavy-not-positive-valence"));
    }

    [Fact]
    public void G_AT_11_negative_heavy_field_yields_negative_valence()
    {
        if (!Active) return;
        var p = AudienceTwin.Project(FieldWith(Channels(fear: 0.8, grief: 0.5, hope: 0.1)));
        p.Valence.Should().BeLessThan(0.0, Reason("negative-heavy-not-negative-valence"));
    }

    [Fact]
    public void G_AT_12_reason_string_carries_ns_and_metrics()
    {
        if (!Active) return;
        var p = AudienceTwin.Project(FieldWith(Channels(hope: 0.3, joy: 0.3, anger: 0.2)));
        p.Reason.Should().StartWith("cinema.reflect.twin", Reason("reason-prefix-drift"));
        p.Reason.Should().Contain("val=", Reason("reason-missing-val"));
        p.Reason.Should().Contain("aro=", Reason("reason-missing-aro"));
        p.Reason.Should().Contain("res=", Reason("reason-missing-res"));
        p.Reason.Should().Contain("cells=1", Reason("reason-missing-cells"));
    }

    private static string ResolveProjectorSource()
    {
        // Walk up from the test bin dir to the repo root, then join the
        // known projector path.
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && dir != null; i++)
        {
            var candidate = Path.Combine(dir, "src", "CinemaOS", "Reflect", "AudienceTwin.cs");
            if (File.Exists(candidate)) return candidate;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new InvalidOperationException("audience-twin-source-not-found");
    }
}
