// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) — gated
// integration test that actually spawns ffmpeg.
//
// Skipped unless RUN_FFMPEG_LAB=1 is set. Charter §11 pattern.

using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

namespace IntegrationTests.CinemaOSDev.TierA.Ffmpeg;

[Trait("Phase", "Dev-D2")]
public sealed class RealFfmpegProcessRunnerTests
{
    private static bool ShouldRun() =>
        string.Equals(
            Environment.GetEnvironmentVariable("RUN_FFMPEG_LAB"),
            "1",
            StringComparison.Ordinal);

    [Fact]
    public void Real_Ffmpeg_Produces_Nonzero_Mp4_File()
    {
        if (!ShouldRun())
        {
            return; // gated; charter §8 + §11 honoured
        }

        var outDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-lab-d2");
        System.IO.Directory.CreateDirectory(outDir);

        var inv = FfmpegKenBurnsPlanner.Plan(
            seed: "real-d2-seed",
            durationSeconds: 1,
            widthPx: 320,
            heightPx: 180,
            fps: 24,
            outputDirectory: outDir);

        var runner = new ProcessFfmpegRunner();
        var result = runner.Run(inv);

        Assert.Equal(0, result.ExitCode);
        Assert.True(result.OutputBytes > 0,
            $"Expected non-zero mp4 bytes, got {result.OutputBytes}. Reason: {result.Reason}");
        Assert.True(System.IO.File.Exists(result.OutputPath));
    }
}
