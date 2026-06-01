// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) tests for the
// FfmpegKenBurnsPlanner pure-static planner.

using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

namespace IntegrationTests.CinemaOSDev.TierA.Ffmpeg;

[Trait("Phase", "Dev-D2")]
public sealed class FfmpegKenBurnsPlannerTests
{
    private const string OutDir = "C:/temp/bcp-cinema-lab-test";

    [Fact]
    public void Plan_Same_Inputs_Produce_Byte_Equal_Invocation()
    {
        var p1 = FfmpegKenBurnsPlanner.Plan("seed-A", 2, 480, 270, 24, OutDir);
        var p2 = FfmpegKenBurnsPlanner.Plan("seed-A", 2, 480, 270, 24, OutDir);
        for (var i = 0; i < p1.Args.Length; i++)
        {
            Assert.True(
                p1.Args[i] == p2.Args[i],
                $"diff at {i}: p1=[{p1.Args[i]}] p2=[{p2.Args[i]}]");
        }
        Assert.Equal(p1.Args.Length, p2.Args.Length);
        Assert.Equal(p1.FilterGraph, p2.FilterGraph);
        Assert.Equal(p1.OutputFileName, p2.OutputFileName);
        Assert.Equal(p1.Reason, p2.Reason);
    }

    [Fact]
    public void Plan_Different_Seeds_Produce_Different_Output_Names()
    {
        var p1 = FfmpegKenBurnsPlanner.Plan("seed-A", 2, 480, 270, 24, OutDir);
        var p2 = FfmpegKenBurnsPlanner.Plan("seed-B", 2, 480, 270, 24, OutDir);
        Assert.NotEqual(p1.OutputFileName, p2.OutputFileName);
    }

    [Fact]
    public void Plan_Args_Contain_Bit_Exact_Flags()
    {
        var p = FfmpegKenBurnsPlanner.Plan("seed-A", 2, 480, 270, 24, OutDir);
        Assert.Contains("+bitexact", p.Args);
        Assert.Contains("-fflags", p.Args);
        Assert.Contains("-flags:v", p.Args);
        Assert.Contains("-flags:a", p.Args);
        Assert.Contains("-pix_fmt", p.Args);
        Assert.Contains("yuv420p", p.Args);
        Assert.Contains("libx264", p.Args);
        Assert.Contains("-an", p.Args);
        Assert.Contains("-y", p.Args);
        Assert.Contains("-nostdin", p.Args);
    }

    [Fact]
    public void Plan_Output_Path_Ends_With_Mp4_Under_OutputDirectory()
    {
        var p = FfmpegKenBurnsPlanner.Plan("seed-A", 2, 480, 270, 24, OutDir);
        var outPath = p.Args[^1];
        Assert.EndsWith(".mp4", outPath, StringComparison.Ordinal);
        Assert.StartsWith(OutDir, outPath.Replace('\\', '/'), StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_Filter_Graph_Includes_Color_Source_And_Zoompan()
    {
        var p = FfmpegKenBurnsPlanner.Plan("seed-A", 2, 480, 270, 24, OutDir);
        Assert.Contains("color=c=black", p.FilterGraph, StringComparison.Ordinal);
        Assert.Contains("zoompan=", p.FilterGraph, StringComparison.Ordinal);
        Assert.Contains("s=480x270", p.FilterGraph, StringComparison.Ordinal);
        Assert.Contains("r=24", p.FilterGraph, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 480, 270, 24)]
    [InlineData(61, 480, 270, 24)]
    [InlineData(2, 63, 270, 24)]
    [InlineData(2, 481, 270, 24)] // odd width
    [InlineData(2, 480, 63, 24)]
    [InlineData(2, 480, 271, 24)] // odd height
    [InlineData(2, 480, 270, 0)]
    [InlineData(2, 480, 270, 61)]
    public void Plan_Throws_On_Out_Of_Range(int dur, int w, int h, int fps)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FfmpegKenBurnsPlanner.Plan("seed-A", dur, w, h, fps, OutDir));
    }

    [Fact]
    public void Plan_Reason_Contains_Ns_And_Seed()
    {
        var p = FfmpegKenBurnsPlanner.Plan("seed-A", 2, 480, 270, 24, OutDir);
        Assert.Contains(FfmpegKenBurnsPlanner.Ns, p.Reason, StringComparison.Ordinal);
        Assert.Contains("seed=seed-A", p.Reason, StringComparison.Ordinal);
        Assert.Contains(FfmpegKenBurnsPlanner.PlannerVersion, p.Reason, StringComparison.Ordinal);
    }
}
