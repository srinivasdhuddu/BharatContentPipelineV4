// Bharat Cinema OS · Tier 2.2 · UPC Compile lock gate.
//
// Pins falsifiable contracts on UpcPerformancePlanCompiler.Compile.
// All facts under env flag RUN_UPC_COMPILE_LOCK except the two
// ungated structural pins (G-UPC-C-1 / G-UPC-C-2).
//
// Reason-trace Ns = "upc.compile.lock".

namespace StackDiscipline.UpcCompile;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.Upc.V1.Compile;
using Xunit;

public sealed class UpcCompileLockGate
{
    public const string Ns      = "upc.compile.lock";
    public const string EnvFlag = "RUN_UPC_COMPILE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static CinemaOsRequest FixtureRequest(
        string jobId = "JOB-2.2",
        long seed = 17L,
        StoryCategory story = StoryCategory.T7KrishnaArjunaMythology,
        NativityLane lane = NativityLane.N02Hindi,
        OutputFormat format = (OutputFormat)1,
        DimensionalStyle dim = (DimensionalStyle)1)
    {
        var unsigned = CinemaOsRequestSigner.Assemble(
            jobId: jobId,
            story: story,
            lane: lane,
            format: format,
            dim: dim,
            seed: seed,
            utcIso: "2026-05-04T12:00:00Z");
        return CinemaOsRequestSigner.Sign(unsigned, D, E, N);
    }

    // ─── G-UPC-C-1 (ungated): env flag + Ns pinned ────────────────────
    [Fact]
    public void G_UPC_C_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_UPC_COMPILE_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("upc.compile.lock", Reason("ns-renamed"));
        UpcPerformancePlanCompiler.Ns.Should().Be("cinema.upc.compile",
            Reason("compiler-ns-renamed"));
        UpcCompiledPerformancePlan.SchemaTag.Should().Be("cinema.upc.compile.v1",
            Reason("compiled-plan-schema-renamed"));
        UpcCompileReasonTrace.SchemaTag.Should().Be("cinema.upc.compile.reason-trace.v1",
            Reason("reason-trace-schema-renamed"));
        UpcCounterfactualBranch.SchemaTag.Should().Be("cinema.upc.compile.counterfactual.v1",
            Reason("counterfactual-schema-renamed"));
    }

    // ─── G-UPC-C-2 (ungated): Reason() echoes Ns ─────────────────────
    [Fact]
    public void G_UPC_C_2_reason_echoes_ns()
    {
        UpcPerformancePlanCompiler.Reason("x").Should().StartWith("cinema.upc.compile|",
            Reason("compiler-reason-must-namespace"));
    }

    // ─── G-UPC-C-3: compile happy-path signs + verifies ──────────────
    [Fact]
    public void G_UPC_C_3_compile_signs_and_verifies()
    {
        if (!Active) return;
        var req  = FixtureRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        plan.Schema.Should().Be("cinema.upc.compile.v1");
        plan.SourceRequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
        plan.CompileHashBlake2b.Should().NotBeNullOrWhiteSpace();
        plan.SignatureHex.Should().NotBeNullOrWhiteSpace();
        UpcPerformancePlanCompiler.Verify(plan, E, N).Should().BeTrue(
            Reason("happy-path-verify-failed"));
    }

    // ─── G-UPC-C-4: determinism — byte-identical receipts ────────────
    [Fact]
    public void G_UPC_C_4_compile_is_deterministic()
    {
        if (!Active) return;
        var req  = FixtureRequest();
        var p1   = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var p2   = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        p1.CompileHashBlake2b.Should().Be(p2.CompileHashBlake2b,
            Reason("compile-hash-not-deterministic"));
        p1.SignatureHex.Should().Be(p2.SignatureHex,
            Reason("signature-not-deterministic"));
        p1.ReasonTraceHashBlake2b.Should().Be(p2.ReasonTraceHashBlake2b,
            Reason("reason-trace-hash-not-deterministic"));
    }

    // ─── G-UPC-C-5: source request hash echoed verbatim ──────────────
    [Fact]
    public void G_UPC_C_5_source_request_hash_echoed()
    {
        if (!Active) return;
        var req  = FixtureRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        plan.SourceRequestHashBlake2b.Should().Be(req.RequestHashBlake2b,
            Reason("source-request-hash-not-echoed"));
        plan.ReasonTrace.SourceRequestHashBlake2b.Should().Be(req.RequestHashBlake2b,
            Reason("reason-trace-source-hash-not-echoed"));
    }

    // ─── G-UPC-C-6: counterfactual axis named + hash distinct ───────
    [Fact]
    public void G_UPC_C_6_counterfactual_distinct_from_chosen()
    {
        if (!Active) return;
        var req  = FixtureRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        plan.Counterfactual.InvertedAxis.Should().Be("story-category",
            Reason("counterfactual-axis-renamed"));
        plan.Counterfactual.CounterfactualReasonTraceHashBlake2b
            .Should().NotBe(plan.ReasonTraceHashBlake2b,
                Reason("counterfactual-hash-collides-with-chosen"));
    }

    // ─── G-UPC-C-7: refuses null request ─────────────────────────────
    [Fact]
    public void G_UPC_C_7_refuses_null_request()
    {
        if (!Active) return;
        Action act = () => UpcPerformancePlanCompiler.Compile(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    // ─── G-UPC-C-8: refuses unsigned request ─────────────────────────
    [Fact]
    public void G_UPC_C_8_refuses_unsigned_request()
    {
        if (!Active) return;
        var req       = FixtureRequest();
        var unsigned1 = req with { RequestHashBlake2b = "" };
        var unsigned2 = req with { SignatureHex = "" };
        Action a1 = () => UpcPerformancePlanCompiler.Compile(unsigned1, D, E, N);
        Action a2 = () => UpcPerformancePlanCompiler.Compile(unsigned2, D, E, N);
        a1.Should().Throw<InvalidOperationException>()
          .WithMessage("*request-unsigned*");
        a2.Should().Throw<InvalidOperationException>()
          .WithMessage("*request-signature-missing*");
    }

    // ─── G-UPC-C-9: refuses empty JobId / UtcIso ─────────────────────
    [Fact]
    public void G_UPC_C_9_refuses_empty_job_id_or_utc()
    {
        if (!Active) return;
        var req = FixtureRequest();
        Action emptyJob = () =>
            UpcPerformancePlanCompiler.Compile(req with { JobId = "" }, D, E, N);
        Action emptyUtc = () =>
            UpcPerformancePlanCompiler.Compile(req with { UtcIso = "" }, D, E, N);
        emptyJob.Should().Throw<InvalidOperationException>()
                .WithMessage("*request-job-id-empty*");
        emptyUtc.Should().Throw<InvalidOperationException>()
                .WithMessage("*request-utc-empty*");
    }

    // ─── G-UPC-C-10: refuses out-of-range enum axes ──────────────────
    [Fact]
    public void G_UPC_C_10_refuses_invalid_axis()
    {
        if (!Active) return;
        var req = FixtureRequest();
        Action bad = () =>
            UpcPerformancePlanCompiler.Compile(
                req with { StoryCategory = (StoryCategory)9999 },
                D, E, N);
        bad.Should().Throw<InvalidOperationException>()
           .WithMessage("*request-story-category-invalid*");
    }

    // ─── G-UPC-C-11: verify rejects tampered chosen reason-trace ────
    [Fact]
    public void G_UPC_C_11_verify_rejects_tampered_reason_trace()
    {
        if (!Active) return;
        var req  = FixtureRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var tampered = plan with
        {
            ReasonTrace = plan.ReasonTrace with { JobId = "JOB-tamper" },
        };
        UpcPerformancePlanCompiler.Verify(tampered, E, N).Should().BeFalse(
            Reason("verify-must-reject-reason-trace-tamper"));
    }

    // ─── G-UPC-C-12: verify rejects swapped counterfactual ──────────
    [Fact]
    public void G_UPC_C_12_verify_rejects_swapped_counterfactual()
    {
        if (!Active) return;
        var req  = FixtureRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        // Replace counterfactual trace with the chosen trace (force collision).
        var spoofed = plan with
        {
            Counterfactual = plan.Counterfactual with
            {
                CounterfactualTrace = plan.ReasonTrace,
                CounterfactualReasonTraceHashBlake2b = plan.ReasonTraceHashBlake2b,
            },
        };
        UpcPerformancePlanCompiler.Verify(spoofed, E, N).Should().BeFalse(
            Reason("verify-must-reject-collision"));
    }

    // ─── G-UPC-C-13: different requests → different compile hashes ──
    [Fact]
    public void G_UPC_C_13_distinct_requests_distinct_compile_hashes()
    {
        if (!Active) return;
        var p1 = UpcPerformancePlanCompiler.Compile(FixtureRequest(jobId: "JOB-A"), D, E, N);
        var p2 = UpcPerformancePlanCompiler.Compile(FixtureRequest(jobId: "JOB-B"), D, E, N);
        p1.CompileHashBlake2b.Should().NotBe(p2.CompileHashBlake2b,
            Reason("distinct-job-ids-must-yield-distinct-hashes"));
    }

    // ─── G-UPC-C-14: counterfactual rotates StoryCategory by +1 ─────
    [Fact]
    public void G_UPC_C_14_counterfactual_rotates_story_axis()
    {
        if (!Active) return;
        var req  = FixtureRequest(story: StoryCategory.T1NewsShortForm);
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        plan.Counterfactual.CounterfactualTrace.StoryCategoryTag
            .Should().Be(StoryCategory.T2DevotionalReel.Tag(),
                Reason("counterfactual-must-be-next-story-category"));
        // Wrap-around: T13 → T1.
        var reqWrap  = FixtureRequest(story: StoryCategory.T13HeroShotRealism);
        var planWrap = UpcPerformancePlanCompiler.Compile(reqWrap, D, E, N);
        planWrap.Counterfactual.CounterfactualTrace.StoryCategoryTag
            .Should().Be(StoryCategory.T1NewsShortForm.Tag(),
                Reason("counterfactual-must-wrap-mod-13"));
    }

    // ─── G-UPC-C-15: reason-trace echoes all five dial axes ─────────
    [Fact]
    public void G_UPC_C_15_reason_trace_echoes_all_five_dials()
    {
        if (!Active) return;
        var req  = FixtureRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var rt   = plan.ReasonTrace;
        rt.StoryCategoryTag.Should().Be(req.StoryCategory.Tag());
        rt.NativityLaneNumber.Should().Be((int)req.NativityLane);
        rt.OutputFormatNumber.Should().Be((int)req.OutputFormat);
        rt.DimensionalStyleNumber.Should().Be((int)req.DimensionalStyle);
        rt.ContractTagTag.Should().Be(req.ContractTag.Tag());
        rt.Seed.Should().Be(req.Seed);
        rt.JobId.Should().Be(req.JobId);
        rt.UtcIso.Should().Be(req.UtcIso);
    }
}
