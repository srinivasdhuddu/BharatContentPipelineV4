// Bharat Cinema OS · Tier 8.5 · ACPBR Regen-Loop Strategy Planner lock gate.
// Env: RUN_TIER8_5_ACPBR_REGEN_LOCK=1
// Proves the dominant-channel → primary-action mapping is locked and that
// physics anomalies drive the expected adjuncts.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V2;
using SharedLibrary.Intelligence.Movie.V3;
using SharedLibrary.Intelligence.Movie.V4;
using SharedLibrary.Intelligence.Movie.V5;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.Upc.V1.Compile;
using Xunit;

namespace StackDiscipline.Tier85AcpbrRegenLockGate;

public sealed class Tier85AcpbrRegenLockGate
{
    private const string Ns = "cinema.acpbr.regen.plan";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER8_5_ACPBR_REGEN_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                jobId:  "job-1",
                story:  StoryCategory.T7KrishnaArjunaMythology,
                lane:   NativityLane.N01Telugu,
                format: OutputFormat.F6MythologicalRuntime,
                dim:    DimensionalStyle.Dim3DFull,
                seed:   42,
                utcIso: "2026-05-04T12:00:00Z"),
            D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                tension, divinity, grief, intimacy, awe, fear, hope, warPressure),
            D, E, N);

    private record Built(MovieCompositionV5 V5,
        IReadOnlyList<AcpbrAudienceConsciousnessTensor> Cs,
        IReadOnlyList<AcpbrPhysicsBeyondRealismField> Ps);

    private static Built BuildAll(string movieId, Func<long, EnsEmotionalTensor>? ensFor = null)
    {
        var req  = MakeRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var v1   = MovieFixtureHelper.BuildV1(movieId, D, E, N);
        var v2   = MovieFixtureHelper.BuildV2(movieId, D, E, N);
        var v3   = MovieComposerV3.Compose(movieId, v2, req, plan, D, E, N);
        var pkt  = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var v4   = MovieComposerV4.Compose(v3, req, pkt, D, E, N);

        ensFor ??= b => MakeEns(b);
        var cs = new List<AcpbrAudienceConsciousnessTensor>((int)v1.BeatCount);
        var ps = new List<AcpbrPhysicsBeyondRealismField>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++)
        {
            var ens = ensFor(i);
            var c = AcpbrConsciousnessProjector.ProjectFromEns(v1, i, ens, D, E, N);
            var p = AcpbrPhysicsBeyondRealismProjector.Project(c, i, D, E, N);
            cs.Add(c);
            ps.Add(p);
        }
        var v5 = MovieComposerV5.Compose(v4, v1, cs, ps, D, E, N);
        return new Built(v5, cs, ps);
    }

    // ---------- ungated structural pins ----------

    [Fact] public void Schema_Pinned() => AcpbrRegenStrategyPlan.SchemaTag.Should().Be("cinema.acpbr.regen.plan.v1");
    [Fact] public void Namespace_Pinned() => AcpbrRegenStrategyPlanner.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format_Pinned() => AcpbrRegenStrategyPlanner.Reason("x").Should().Be(Ns + "/x");

    [Fact] public void Primary_Action_Map_Covers_All_8_Channels()
    {
        foreach (var ch in new[] { "attention","awe","catharsis","empathy","fear","joy","suspense","surrender" })
            AcpbrRegenStrategyPlan.PrimaryActionByChannel.Should().ContainKey(ch);
    }

    // ---------- env-gated facts ----------

    [Fact] public void Plan_Verify_RoundTrip()
    {
        if (!Active) return;
        var b = BuildAll("film-rt");
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        AcpbrRegenStrategyPlanner.Verify(p, E, N).Should().BeTrue();
        p.Entries.Should().HaveCount((int)b.V5.BeatCount);
        p.SourceMovieV5HashHex.Should().Be(b.V5.CompositionV5HashBlake2bHex);
    }

    [Fact] public void Primary_Action_Matches_Dominant_Channel_Every_Beat()
    {
        if (!Active) return;
        var b = BuildAll("film-prim");
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        for (int i = 0; i < p.Entries.Count; i++)
        {
            var expected = AcpbrRegenStrategyPlan.PrimaryActionByChannel[b.Cs[i].DominantChannelName];
            p.Entries[i].PrimaryAction.Should().Be(expected);
            p.Entries[i].DominantChannel.Should().Be(b.Cs[i].DominantChannelName);
            p.Entries[i].BeatId.Should().Be(i);
        }
    }

    [Fact] public void Fear_Dominant_Yields_TightenPacing()
    {
        if (!Active) return;
        var b = BuildAll("film-fear", ensFor: i => MakeEns(i, 0.10, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.10));
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        p.Entries.Should().OnlyContain(e => e.DominantChannel == "fear" && e.PrimaryAction == "tighten-pacing");
    }

    [Fact] public void Awe_Dominant_Yields_SlowReveal()
    {
        if (!Active) return;
        var b = BuildAll("film-awe", ensFor: i => MakeEns(i, 0.05, 0.10, 0.05, 0.10, 0.95, 0.05, 0.10, 0.05));
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        p.Entries.Should().OnlyContain(e => e.DominantChannel == "awe" && e.PrimaryAction == "slow-reveal");
    }

    [Fact] public void HighChaos_Adds_StabilizeFrame()
    {
        if (!Active) return;
        // high fear + suspense → chaos > 0.65
        var b = BuildAll("film-chaos", ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        p.Entries.Should().OnlyContain(e => e.AdjunctActions.Contains("stabilize-frame"));
    }

    [Fact] public void HighSanctity_Adds_BloomBias()
    {
        if (!Active) return;
        // high awe + surrender + empathy → light-sanctity > 0.6
        var b = BuildAll("film-sanct", ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.95, 0.05, 0.30, 0.05));
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        p.Entries.Should().OnlyContain(e => e.AdjunctActions.Contains("bloom-bias"));
    }

    [Fact] public void HighTimeDilation_Adds_ExtendShot()
    {
        if (!Active) return;
        var b = BuildAll("film-slow", ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.95, 0.05, 0.30, 0.05));
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        p.Entries.Should().OnlyContain(e => e.AdjunctActions.Contains("extend-shot-length"));
    }

    [Fact] public void LowTimeDilation_Adds_CutShorter()
    {
        if (!Active) return;
        var b = BuildAll("film-fast", ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        p.Entries.Should().OnlyContain(e => e.AdjunctActions.Contains("cut-shorter"));
    }

    [Fact] public void Urgency_Scales_With_DominantValue_And_Adjuncts()
    {
        if (!Active) return;
        var calm = BuildAll("film-calm", ensFor: i => MakeEns(i, 0.30, 0.30, 0.20, 0.30, 0.30, 0.20, 0.50, 0.20));
        var loud = BuildAll("film-loud", ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var pc = AcpbrRegenStrategyPlanner.Plan(calm.V5, calm.Cs, calm.Ps, D, E, N);
        var pl = AcpbrRegenStrategyPlanner.Plan(loud.V5, loud.Cs, loud.Ps, D, E, N);
        pl.Entries.Max(e => e.UrgencyScore).Should().BeGreaterThan(pc.Entries.Max(e => e.UrgencyScore));
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var b = BuildAll("film-det");
        var a = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        var c = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        c.PlanHashBlake2bHex.Should().Be(a.PlanHashBlake2bHex);
        c.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_V5()
    {
        if (!Active) return;
        var b = BuildAll("film-nv5");
        Action act = () => AcpbrRegenStrategyPlanner.Plan(null!, b.Cs, b.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v5-null*");
    }

    [Fact] public void Refuses_Tampered_V5()
    {
        if (!Active) return;
        var b = BuildAll("film-tv5");
        var bad = b.V5 with { MovieId = b.V5.MovieId + "-x" };
        Action act = () => AcpbrRegenStrategyPlanner.Plan(bad, b.Cs, b.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v5-unverified*");
    }

    [Fact] public void Refuses_Consciousness_Hash_Mismatch()
    {
        if (!Active) return;
        var b1 = BuildAll("film-ch1");
        var b2 = BuildAll("film-ch2");
        // Swap beat-0 consciousness — hash no longer matches v5.AcpbrConsciousnessHashes[0]
        var spliced = b1.Cs.ToList();
        spliced[0] = b2.Cs[0];
        Action act = () => AcpbrRegenStrategyPlanner.Plan(b1.V5, spliced, b1.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*consciousness-hash-mismatch*");
    }

    [Fact] public void Refuses_Physics_Hash_Mismatch()
    {
        if (!Active) return;
        var b1 = BuildAll("film-ph1");
        var b2 = BuildAll("film-ph2");
        var spliced = b1.Ps.ToList();
        spliced[0] = b2.Ps[0];
        Action act = () => AcpbrRegenStrategyPlanner.Plan(b1.V5, b1.Cs, spliced, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*physics-hash-mismatch*");
    }

    [Fact] public void Verify_Rejects_Wrong_PrimaryAction()
    {
        if (!Active) return;
        var b = BuildAll("film-vrej");
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        // forge: keep dominant=fear but stamp primary=warm-grade (joy's action)
        var rewritten = p.Entries.Select((e, i) => i == 0
            ? e with { PrimaryAction = "warm-grade" }
            : e).ToList();
        var bad = p with { Entries = rewritten };
        AcpbrRegenStrategyPlanner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void DistinctReasonContainsActionSet()
    {
        if (!Active) return;
        var b = BuildAll("film-rs");
        var p = AcpbrRegenStrategyPlanner.Plan(b.V5, b.Cs, b.Ps, D, E, N);
        p.ReasonTrace.Should().Contain(r => r.Contains("action-set="));
        p.ReasonTrace.Should().Contain(r => r.Contains("max-urgency="));
    }
}
