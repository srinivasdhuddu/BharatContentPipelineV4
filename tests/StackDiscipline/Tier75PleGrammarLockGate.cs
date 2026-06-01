// Bharat Cinema OS · Tier 7.5 · PLE E40 grammar binding + Movie V4 lock gate.
// Env: RUN_TIER7_5_PLE_GRAMMAR_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Movie.V2;
using SharedLibrary.Intelligence.Movie.V3;
using SharedLibrary.Intelligence.Movie.V4;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.Upc.V1.Compile;
using Xunit;

namespace StackDiscipline.Tier75PleGrammarLockGate;

public sealed class Tier75PleGrammarLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER7_5_PLE_GRAMMAR_LOCK") == "1";

    private static CinemaOsRequest MakeRequest(NativityLane lane = NativityLane.N01Telugu, string jobId = "job-1", long seed = 42) =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                jobId:  jobId,
                story:  StoryCategory.T7KrishnaArjunaMythology,
                lane:   lane,
                format: OutputFormat.F6MythologicalRuntime,
                dim:    DimensionalStyle.Dim3DFull,
                seed:   seed,
                utcIso: "2026-05-04T12:00:00Z"),
            D, E, N);

    private static UpcCompiledPerformancePlan MakePlan(CinemaOsRequest r) =>
        UpcPerformancePlanCompiler.Compile(r, D, E, N);

    private static MovieCompositionV2 BuildV2(string movieId) =>
        StackDiscipline.MovieFixtureHelper.BuildV2(movieId, D, E, N);

    private static MovieCompositionV3 BuildV3(string movieId, CinemaOsRequest req) =>
        MovieComposerV3.Compose(movieId, BuildV2(movieId), req, MakePlan(req), D, E, N);

    // ---------- ungated structural pins ----------

    [Fact] public void Schema_Pinned()
    {
        PleGrammarAuditPacket.SchemaTag.Should().Be("cinema.ple.grammar.audit.v1");
        PleGrammarAuditPacket.MinRuleCount.Should().Be(4);
        MovieCompositionV4.SchemaTag.Should().Be("cinema.movie.composition.v4");
        MovieCompositionV4.MinReasonTraceCount.Should().Be(4);
    }

    [Fact] public void Namespace_Pinned()
    {
        PleGrammarAuditor.Ns.Should().Be("cinema.ple.grammar.audit.v1");
        MovieComposerV4.Ns.Should().Be("cinema.movie.composition.v4");
    }

    [Fact] public void Reason_Format_Pinned()
    {
        PleGrammarAuditor.Reason("x").Should().Be("cinema.ple.grammar.audit.v1/x");
        MovieComposerV4.Reason("x").Should().Be("cinema.movie.composition.v4/x");
    }

    [Fact] public void Rule_Canon_Covers_All_17_Lanes()
    {
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            var rules = PleGrammarRuleCanon.Rules(lane);
            rules.Should().HaveCountGreaterOrEqualTo(PleGrammarAuditPacket.MinRuleCount);
            rules.Select(r => r.RuleId).Should().Contain(new[]
            {
                "word-order", "noun-genders", "verb-tenses", "sandhi-joiners",
            });
        }
    }

    // ---------- env-gated facts ----------

    [Fact] public void Audit_RoundTrip_All_Lanes()
    {
        if (!Active) return;
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            var p = PleGrammarAuditor.Audit(lane, D, E, N);
            PleGrammarAuditor.Verify(p, E, N).Should().BeTrue($"lane {lane} must verify");
            p.Lane.Should().Be(lane);
            p.LaneTag.Should().Be(lane.Tag());
        }
    }

    [Fact] public void Audit_Determinism()
    {
        if (!Active) return;
        var a = PleGrammarAuditor.Audit(NativityLane.N01Telugu, D, E, N);
        var b = PleGrammarAuditor.Audit(NativityLane.N01Telugu, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Audit_Different_Lanes_Different_Hash()
    {
        if (!Active) return;
        var te = PleGrammarAuditor.Audit(NativityLane.N01Telugu, D, E, N);
        var sa = PleGrammarAuditor.Audit(NativityLane.N13Sanskrit, D, E, N);
        sa.PacketHashBlake2bHex.Should().NotBe(te.PacketHashBlake2bHex);
    }

    [Fact] public void Audit_Tamper_Rejected()
    {
        if (!Active) return;
        var p = PleGrammarAuditor.Audit(NativityLane.N01Telugu, D, E, N);
        var bad = p with { Rules = p.Rules.Select((r, i) => i == 0 ? r with { Assertion = "SVO" } : r).ToList() };
        PleGrammarAuditor.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void V4_Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var req = MakeRequest();
        var v3 = BuildV3("film1", req);
        var pkt = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var v4 = MovieComposerV4.Compose(v3, req, pkt, D, E, N);
        MovieComposerV4.Verify(v4, E, N).Should().BeTrue();
        v4.LaneTag.Should().Be(req.NativityLane.Tag());
        v4.GrammarPacketHashHex.Should().Be(pkt.PacketHashBlake2bHex);
        v4.V3CompositionHashHex.Should().Be(v3.CompositionV3HashBlake2bHex);
    }

    [Fact] public void V4_Refuses_Grammar_Lane_Mismatch()
    {
        if (!Active) return;
        var req = MakeRequest(NativityLane.N01Telugu);
        var v3 = BuildV3("film1", req);
        var wrongPkt = PleGrammarAuditor.Audit(NativityLane.N13Sanskrit, D, E, N);
        Action act = () => MovieComposerV4.Compose(v3, req, wrongPkt, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*grammar-lane-mismatch*");
    }

    [Fact] public void V4_Refuses_V3_Request_Mismatch()
    {
        if (!Active) return;
        var reqA = MakeRequest(NativityLane.N01Telugu, "job-A", 100);
        var reqB = MakeRequest(NativityLane.N01Telugu, "job-B", 200);
        var v3A = BuildV3("film1", reqA);
        var pkt = PleGrammarAuditor.Audit(reqB.NativityLane, D, E, N);
        Action act = () => MovieComposerV4.Compose(v3A, reqB, pkt, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v3-request-mismatch*");
    }

    [Fact] public void V4_Refuses_Tampered_V3()
    {
        if (!Active) return;
        var req = MakeRequest();
        var v3 = BuildV3("film1", req);
        var pkt = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var bad = v3 with { MovieId = v3.MovieId + "-x" };
        Action act = () => MovieComposerV4.Compose(bad, req, pkt, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v3-unverified*");
    }

    [Fact] public void V4_Refuses_Tampered_Grammar()
    {
        if (!Active) return;
        var req = MakeRequest();
        var v3 = BuildV3("film1", req);
        var pkt = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var bad = pkt with { PacketHashBlake2bHex = new string('0', 64) };
        Action act = () => MovieComposerV4.Compose(v3, req, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*grammar-unverified*");
    }

    [Fact] public void V4_Determinism()
    {
        if (!Active) return;
        var req = MakeRequest();
        var v3 = BuildV3("film1", req);
        var pkt = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var a = MovieComposerV4.Compose(v3, req, pkt, D, E, N);
        var b = MovieComposerV4.Compose(v3, req, pkt, D, E, N);
        b.CompositionV4HashBlake2bHex.Should().Be(a.CompositionV4HashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void V4_All_17_Lanes_End_To_End()
    {
        if (!Active) return;
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            var req = MakeRequest(lane);
            var v3 = BuildV3("film-" + lane.Tag(), req);
            var pkt = PleGrammarAuditor.Audit(lane, D, E, N);
            var v4 = MovieComposerV4.Compose(v3, req, pkt, D, E, N);
            MovieComposerV4.Verify(v4, E, N).Should().BeTrue($"lane {lane}");
        }
    }
}
