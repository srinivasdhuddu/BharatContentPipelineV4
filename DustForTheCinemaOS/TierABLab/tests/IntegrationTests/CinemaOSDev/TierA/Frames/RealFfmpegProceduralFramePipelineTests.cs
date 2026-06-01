// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) — gated
// end-to-end test that generates a real frame, plans a real
// invocation, spawns real ffmpeg, and asserts a real mp4 lands.
//
// Skipped unless RUN_FFMPEG_LAB=1. Charter §11 pattern.

using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;
using SharedLibrary.Intelligence.Lab.TierA.Frames;

namespace IntegrationTests.CinemaOSDev.TierA.Frames;

[Trait("Phase", "Dev-D3")]
public sealed class RealFfmpegProceduralFramePipelineTests
{
    private static bool ShouldRun() =>
        string.Equals(
            Environment.GetEnvironmentVariable("RUN_FFMPEG_LAB"),
            "1",
            StringComparison.Ordinal);

    [Fact]
    public void Real_Procedural_Frame_Through_Real_Ffmpeg_Produces_Mp4()
    {
        if (!ShouldRun())
        {
            return; // gated; disclosed in plan + commit
        }

        var framesDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-frames-d3");
        var outDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-lab-d3");
        System.IO.Directory.CreateDirectory(framesDir);
        System.IO.Directory.CreateDirectory(outDir);

        var src = new ProceduralGradientFrameSource(framesDir);
        var frame = src.Produce("real-d3-seed", 320, 180);
        Assert.Single(frame.FramePaths);
        Assert.True(System.IO.File.Exists(frame.FramePaths[0]));

        var inv = FfmpegKenBurnsImagePlanner.Plan(
            seed: "real-d3-seed",
            inputImagePath: frame.FramePaths[0],
            durationSeconds: 1,
            widthPx: 320,
            heightPx: 180,
            fps: 24,
            outputDirectory: outDir);

        var runner = new ProcessFfmpegRunner();
        var result = runner.Run(inv);

        Assert.Equal(0, result.ExitCode);
        Assert.True(result.OutputBytes >= 1024,
            $"Expected mp4 >= 1 KB, got {result.OutputBytes}. Reason: {result.Reason}");
        Assert.True(System.IO.File.Exists(result.OutputPath));
    }
}
