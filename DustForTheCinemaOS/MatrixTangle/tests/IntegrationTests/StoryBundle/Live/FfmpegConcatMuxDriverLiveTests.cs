// P2.8 LIVE — env-gated ffmpeg subprocess smoke. NOT in Vow-11
// charter (namespace ends in `Live`). Silently returns when
// `RUN_REAL_MUX` is not set or `BCP_FFMPEG_EXE` does not point at
// a real ffmpeg binary. Operator runbook: docs/runbooks/STORY_BUNDLE_RUNBOOK.md.

using System;
using System.IO;
using FluentAssertions;
using SharedLibrary.StoryBundle;
using SharedLibrary.StoryBundle.Live;
using Xunit;

namespace IntegrationTests.StoryBundle.Live;

[Trait("Phase", "Phase2-P2.8-StoryBundle-Live")]
public sealed class FfmpegConcatMuxDriverLiveTests
{
    public const string Ns = "cinema.phase2.story-bundle.live";

    [Fact(DisplayName = Ns + " | T01 ffmpeg concat-demuxer mux (env-gated)")]
    public void Invoke_T01_ConcatMux()
    {
        if (Environment.GetEnvironmentVariable("RUN_REAL_MUX") != "1") return;
        var exe = Environment.GetEnvironmentVariable("BCP_FFMPEG_EXE");
        if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return;

        var plan = StoryOutputBundleMatrix.Plan("T01");
        var res  = FfmpegConcatMuxDriver.Invoke(plan, exe, RepoRoot(), TimeSpan.FromMinutes(5));
        res.Success.Should().BeTrue("ffmpeg output: " + res.StdErrTail);
        res.FinalOutputExists.Should().BeTrue();
        res.FinalOutputBytes.Should().BeGreaterThan(0);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");
        return dir.FullName;
    }
}
