// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) — gated
// end-to-end test that generates real frame + voice + bgm,
// spawns real ffmpeg twice (silent video → mux), and asserts
// a final muxed mp4 lands.
//
// Skipped unless RUN_FFMPEG_LAB=1. Charter §11 pattern.

using SharedLibrary.Intelligence.Lab.TierA.Audio;
using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;
using SharedLibrary.Intelligence.Lab.TierA.Frames;

namespace IntegrationTests.CinemaOSDev.TierA.Audio;

[Trait("Phase", "Dev-D4")]
public sealed class RealFfmpegMuxPipelineTests
{
    private static bool ShouldRun() =>
        string.Equals(
            Environment.GetEnvironmentVariable("RUN_FFMPEG_LAB"),
            "1",
            StringComparison.Ordinal);

    [Fact]
    public void Real_Frame_Plus_Voice_Plus_Bgm_Through_Real_Ffmpeg_Produces_Muxed_Mp4()
    {
        if (!ShouldRun())
        {
            return; // gated
        }

        var framesDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-frames-d4");
        var audioDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-audio-d4");
        var outDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-lab-d4");
        System.IO.Directory.CreateDirectory(framesDir);
        System.IO.Directory.CreateDirectory(audioDir);
        System.IO.Directory.CreateDirectory(outDir);

        var frame = new ProceduralGradientFrameSource(framesDir)
            .Produce("real-d4-seed", 320, 180);
        var voice = new ProceduralSineAudioSource(AudioRole.Voice, audioDir)
            .Produce("real-d4-seed", 1000);
        var bgm = new ProceduralSineAudioSource(AudioRole.Bgm, audioDir)
            .Produce("real-d4-seed", 1000);

        // Step 1: real silent video.
        var videoInv = FfmpegKenBurnsImagePlanner.Plan(
            seed: "real-d4-seed",
            inputImagePath: frame.FramePaths[0],
            durationSeconds: 1,
            widthPx: 320, heightPx: 180, fps: 24,
            outputDirectory: outDir);
        var runner = new ProcessFfmpegRunner();
        var videoResult = runner.Run(videoInv);
        Assert.Equal(0, videoResult.ExitCode);
        Assert.True(System.IO.File.Exists(videoResult.OutputPath));

        // Step 2: real mux.
        var muxInv = FfmpegMuxPlanner.Plan(
            seed: "real-d4-seed",
            silentVideoPath: videoResult.OutputPath,
            voiceWavPath: voice.FilePath,
            bgmWavPath: bgm.FilePath,
            durationSeconds: 1,
            outputDirectory: outDir);
        var muxResult = runner.Run(muxInv);

        Assert.Equal(0, muxResult.ExitCode);
        Assert.True(muxResult.OutputBytes >= 1024,
            $"Expected muxed mp4 >= 1 KB, got {muxResult.OutputBytes}. Reason: {muxResult.Reason}");
        Assert.True(System.IO.File.Exists(muxResult.OutputPath));
    }
}
