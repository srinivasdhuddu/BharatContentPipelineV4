using SharedLibrary.Telemetry;
using Xunit;

namespace IntegrationTests.Telemetry;

/// <summary>
/// LEVEL3 Phase 16 — RequestEnvelopeLogger contracts.
///
/// The envelope is the determinism contract on the wire: a single JSON
/// line whose keys (ts, service, route, jobId, stageId, seed,
/// kernelTraceId, status, durationMs) appear in stable order so log
/// scrapers and replay tools can index without parsing JSON.
/// </summary>
public class RequestEnvelopeLoggerTests
{
    private static RequestEnvelope Sample() => new(
        TimestampUtc:  "2026-05-04T12:00:00Z",
        Service:       "OrchestratorService",
        Route:         "/api/cil/flow/run",
        JobId:         "job-1",
        StageId:       "cil-predict",
        Seed:          42,
        KernelTraceId: "VL.cog.predict#abc",
        Status:        200,
        DurationMs:    37);

    [Fact]
    public void Format_Emits_SingleLine_Json_With_Stable_Key_Order()
    {
        var line = RequestEnvelopeLogger.Format(Sample());
        Assert.DoesNotContain('\n', line);
        // Keys appear in declared order.
        var idxTs    = line.IndexOf("\"ts\"");
        var idxSvc   = line.IndexOf("\"service\"");
        var idxRoute = line.IndexOf("\"route\"");
        var idxJob   = line.IndexOf("\"jobId\"");
        var idxStage = line.IndexOf("\"stageId\"");
        var idxSeed  = line.IndexOf("\"seed\"");
        var idxTrace = line.IndexOf("\"kernelTraceId\"");
        var idxStat  = line.IndexOf("\"status\"");
        var idxDur   = line.IndexOf("\"durationMs\"");
        Assert.True(idxTs < idxSvc);
        Assert.True(idxSvc < idxRoute);
        Assert.True(idxRoute < idxJob);
        Assert.True(idxJob < idxStage);
        Assert.True(idxStage < idxSeed);
        Assert.True(idxSeed < idxTrace);
        Assert.True(idxTrace < idxStat);
        Assert.True(idxStat < idxDur);
    }

    [Fact]
    public void Format_Carries_Determinism_Envelope_NonNull()
    {
        var line = RequestEnvelopeLogger.Format(Sample());
        Assert.Contains("\"jobId\":\"job-1\"", line);
        Assert.Contains("\"stageId\":\"cil-predict\"", line);
        Assert.Contains("\"seed\":42", line);
        Assert.Contains("\"kernelTraceId\":\"VL.cog.predict#abc\"", line);
        Assert.Contains("\"status\":200", line);
        Assert.Contains("\"durationMs\":37", line);
    }

    [Fact]
    public void Format_Is_Deterministic_For_Identical_Envelope()
    {
        var a = RequestEnvelopeLogger.Format(Sample());
        var b = RequestEnvelopeLogger.Format(Sample());
        Assert.Equal(a, b);
    }

    [Fact]
    public void Format_Escapes_Hostile_Characters()
    {
        var hostile = Sample() with { Route = "/api/\"evil\"\n" };
        var line = RequestEnvelopeLogger.Format(hostile);
        Assert.DoesNotContain('\n', line);
        // The escape MUST be JSON-conformant (\u002F or \" — Encode emits \u0022).
        Assert.Contains("evil", line);
    }

    [Fact]
    public void Bump_And_Get_Are_Linear()
    {
        RequestEnvelopeLogger.ResetForTests();
        Assert.Equal(0, RequestEnvelopeLogger.Get("requests_total"));
        Assert.Equal(1, RequestEnvelopeLogger.Bump("requests_total"));
        Assert.Equal(2, RequestEnvelopeLogger.Bump("requests_total"));
        Assert.Equal(2, RequestEnvelopeLogger.Get("requests_total"));
    }

    [Fact]
    public void Freeze_Counter_Bumps_Exactly_Once_Per_Call()
    {
        RequestEnvelopeLogger.ResetForTests();
        RequestEnvelopeLogger.Bump("freeze_total");
        RequestEnvelopeLogger.Bump("freeze_total");
        RequestEnvelopeLogger.Bump("freeze_total");
        Assert.Equal(3, RequestEnvelopeLogger.Get("freeze_total"));
    }

    [Fact]
    public void FormatPrometheus_Sorts_Counters_And_Has_LineFeed_Separator()
    {
        RequestEnvelopeLogger.ResetForTests();
        RequestEnvelopeLogger.Bump("zz_last", 7);
        RequestEnvelopeLogger.Bump("aa_first", 3);
        var prom = RequestEnvelopeLogger.FormatPrometheus();
        var lines = prom.Split('\n', System.StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal("aa_first 3", lines[0]);
        Assert.Equal("zz_last 7",  lines[1]);
    }

    [Fact]
    public void Snapshot_Is_Sorted_And_Stable()
    {
        RequestEnvelopeLogger.ResetForTests();
        RequestEnvelopeLogger.Bump("b");
        RequestEnvelopeLogger.Bump("a");
        var s = RequestEnvelopeLogger.Snapshot();
        Assert.Equal(2, s.Count);
        Assert.Equal("a", s[0].Key);
        Assert.Equal("b", s[1].Key);
    }
}
