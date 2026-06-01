// P2.10 LIVE — env-gated end-to-end T01 first-output smoke. NOT in
// Vow-11 charter (`Live` namespace suffix). Skipped silently when
// `RUN_REAL_T01` is not set.

using System;
using System.IO;
using FluentAssertions;
using SharedLibrary.FirstOutput.Live;
using Xunit;

namespace IntegrationTests.FirstOutput.Live;

[Trait("Phase", "Phase2-P2.10-T01FirstOutput-Live")]
public sealed class T01FirstOutputRunnerLiveTests
{
    public const string Ns = "cinema.phase2.t01-first-output.live";

    [Fact(DisplayName = Ns + " | live T01 end-to-end on Blender-equipped box")]
    public void Live_T01_E2E()
    {
        var flag = Environment.GetEnvironmentVariable(T01FirstOutputRunner.EnvFlag);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // operator did not opt-in; silent skip

        var blender = Environment.GetEnvironmentVariable(T01FirstOutputRunner.EnvBlenderExe);
        var ffmpeg  = Environment.GetEnvironmentVariable(T01FirstOutputRunner.EnvFfmpegExe);
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(Ns + "|BCP_BLENDER_EXE missing/invalid");
        if (string.IsNullOrWhiteSpace(ffmpeg)  || !File.Exists(ffmpeg))
            throw new InvalidOperationException(Ns + "|BCP_FFMPEG_EXE missing/invalid");

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");

        var result = T01FirstOutputRunner.Invoke(
            blenderExeAbsPath: blender!,
            ffmpegExeAbsPath:  ffmpeg!,
            repoRootAbsPath:   dir.FullName,
            perStepTimeout:    TimeSpan.FromMinutes(10));

        result.Should().NotBeNull();
        result.GatePass.Should().BeTrue();
        result.ShotResults.Count.Should().Be(5);
        result.MuxResult.Should().NotBeNull();
        result.Success.Should().BeTrue(result.Reason);
    }
}
