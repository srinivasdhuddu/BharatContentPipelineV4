// Bharat Cinema OS · Tier 9.1 · ACPBR Render-Instruction Translator lock gate.
// Env: RUN_TIER9_1_ACPBR_RENDER_LOCK=1
// Proves render-engine parameters track ACPBR physics arc + regen plan.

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

namespace StackDiscipline.Tier91AcpbrRenderLockGate;

public sealed class Tier91AcpbrRenderLockGate
{
    private const string Ns = "cinema.acpbr.render.packet";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER9_1_ACPBR_RENDER_LOCK") == "1";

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
        IReadOnlyList<AcpbrPhysicsBeyondRealismField> Ps,
        AcpbrRegenStrategyPlan Regen);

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
            var c = AcpbrConsciousnessProjector.ProjectFromEns(v1, i, ensFor(i), D, E, N);
            var p = AcpbrPhysicsBeyondRealismProjector.Project(c, i, D, E, N);
            cs.Add(c); ps.Add(p);
        }
        var v5 = MovieComposerV5.Compose(v4, v1, cs, ps, D, E, N);
        var regen = AcpbrRegenStrategyPlanner.Plan(v5, cs, ps, D, E, N);
        return new Built(v5, cs, ps, regen);
    }

    // ---------- ungated pins ----------
    [Fact] public void Schema_Pinned() => AcpbrRenderInstructionPacket.SchemaTag.Should().Be("cinema.acpbr.render.packet.v1");
    [Fact] public void Namespace_Pinned() => AcpbrRenderInstructionTranslator.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format_Pinned() => AcpbrRenderInstructionTranslator.Reason("x").Should().Be(Ns + "/x");

    // ---------- env-gated ----------
    [Fact] public void Translate_Verify_RoundTrip()
    {
        if (!Active) return;
        var b = BuildAll("film-rt");
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        AcpbrRenderInstructionTranslator.Verify(p, E, N).Should().BeTrue();
        p.Instructions.Should().HaveCount((int)b.V5.BeatCount);
        p.SourceMovieV5HashHex.Should().Be(b.V5.CompositionV5HashBlake2bHex);
        p.SourceRegenPlanHashHex.Should().Be(b.Regen.PlanHashBlake2bHex);
    }

    [Fact] public void FrameDuration_Mirrors_TimeDilation_PerBeat()
    {
        if (!Active) return;
        var b = BuildAll("film-fd");
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        for (int i = 0; i < p.Instructions.Count; i++)
        {
            var td = b.Ps[i].Fields.First(f => f.Name == "time-dilation").Value;
            p.Instructions[i].FrameDurationMultiplier.Should().BeApproximately(td, 1e-12);
        }
    }

    [Fact] public void HighSanctity_LiftsBloom()
    {
        if (!Active) return;
        var b = BuildAll("film-bloom", ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.95, 0.05, 0.30, 0.05));
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        p.Instructions.Should().OnlyContain(ins => ins.BloomStrength > 0.9);
    }

    [Fact] public void HighChaos_LiftsCameraShake()
    {
        if (!Active) return;
        var b = BuildAll("film-shake", ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        p.Instructions.Should().OnlyContain(ins => ins.CameraShakeAmplitude > 0.30);
    }

    [Fact] public void PositiveCurvature_GivesWarmthPositive()
    {
        if (!Active) return;
        var b = BuildAll("film-warm", ensFor: i => MakeEns(i, 0.05, 0.60, 0.05, 0.80, 0.20, 0.05, 0.90, 0.05));
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        p.Instructions.Should().OnlyContain(ins => ins.WorldAmbientWarmth > 0.0);
    }

    [Fact] public void NegativeCurvature_GivesWarmthNegative()
    {
        if (!Active) return;
        var b = BuildAll("film-cool", ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.60));
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        p.Instructions.Should().OnlyContain(ins => ins.WorldAmbientWarmth < 0.0);
    }

    [Fact] public void PrimaryAction_And_Adjuncts_Mirrored_From_Regen()
    {
        if (!Active) return;
        var b = BuildAll("film-mirror");
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        for (int i = 0; i < p.Instructions.Count; i++)
        {
            p.Instructions[i].PrimaryAction.Should().Be(b.Regen.Entries[i].PrimaryAction);
            p.Instructions[i].AdjunctActions.Should().BeEquivalentTo(b.Regen.Entries[i].AdjunctActions);
        }
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var b = BuildAll("film-det");
        var a = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        var c = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        c.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        c.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_V5()
    {
        if (!Active) return;
        var b = BuildAll("film-nv5");
        Action act = () => AcpbrRenderInstructionTranslator.Translate(null!, b.Ps, b.Regen, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v5-null*");
    }

    [Fact] public void Refuses_Null_Physics()
    {
        if (!Active) return;
        var b = BuildAll("film-np");
        Action act = () => AcpbrRenderInstructionTranslator.Translate(b.V5, null!, b.Regen, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*physics-null*");
    }

    [Fact] public void Refuses_Null_Regen()
    {
        if (!Active) return;
        var b = BuildAll("film-nr");
        Action act = () => AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, null!, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*regen-null*");
    }

    [Fact] public void Refuses_Regen_V5_Mismatch()
    {
        if (!Active) return;
        var b1 = BuildAll("film-rm1");
        var b2 = BuildAll("film-rm2");
        Action act = () => AcpbrRenderInstructionTranslator.Translate(b1.V5, b1.Ps, b2.Regen, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*regen-v5-mismatch*");
    }

    [Fact] public void Refuses_Tampered_V5()
    {
        if (!Active) return;
        var b = BuildAll("film-tv5");
        var bad = b.V5 with { MovieId = b.V5.MovieId + "-x" };
        Action act = () => AcpbrRenderInstructionTranslator.Translate(bad, b.Ps, b.Regen, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v5-unverified*");
    }

    [Fact] public void Refuses_Physics_Hash_Mismatch()
    {
        if (!Active) return;
        var b1 = BuildAll("film-ph1");
        var b2 = BuildAll("film-ph2");
        var spliced = b1.Ps.ToList();
        spliced[0] = b2.Ps[0];
        Action act = () => AcpbrRenderInstructionTranslator.Translate(b1.V5, spliced, b1.Regen, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*physics-hash-mismatch*");
    }

    [Fact] public void Verify_Rejects_OutOfRange_Bloom()
    {
        if (!Active) return;
        var b = BuildAll("film-vrej");
        var p = AcpbrRenderInstructionTranslator.Translate(b.V5, b.Ps, b.Regen, D, E, N);
        var rewritten = p.Instructions.Select((ins, i) => i == 0
            ? ins with { BloomStrength = 3.0 }
            : ins).ToList();
        var bad = p with { Instructions = rewritten };
        AcpbrRenderInstructionTranslator.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void AllInstructions_WithinDeclaredRanges_AtExtremes()
    {
        if (!Active) return;
        var bHi = BuildAll("film-hi", ensFor: i => MakeEns(i, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0));
        var bLo = BuildAll("film-lo", ensFor: i => MakeEns(i, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0));
        var pHi = AcpbrRenderInstructionTranslator.Translate(bHi.V5, bHi.Ps, bHi.Regen, D, E, N);
        var pLo = AcpbrRenderInstructionTranslator.Translate(bLo.V5, bLo.Ps, bLo.Regen, D, E, N);
        AcpbrRenderInstructionTranslator.Verify(pHi, E, N).Should().BeTrue();
        AcpbrRenderInstructionTranslator.Verify(pLo, E, N).Should().BeTrue();
    }
}
