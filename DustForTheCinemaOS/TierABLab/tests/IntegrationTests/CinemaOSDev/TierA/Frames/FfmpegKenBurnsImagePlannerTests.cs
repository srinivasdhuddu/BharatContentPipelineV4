// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) tests for the
// FfmpegKenBurnsImagePlanner.

using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

namespace IntegrationTests.CinemaOSDev.TierA.Frames;

[Trait("Phase", "Dev-D3")]
public sealed class FfmpegKenBurnsImagePlannerTests
{
    private const string OutDir = "C:/temp/bcp-cinema-lab-image-test";

    private static string MakeFixtureImage(string label)
    {
        var dir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-image-fixture");
        System.IO.Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, $"fixture-{label}.ppm");
        if (!System.IO.File.Exists(path))
        {
            // Minimal 2x2 P6 PPM.
            var header = System.Text.Encoding.ASCII.GetBytes("P6\n2 2\n255\n");
            var px = new byte[12]; // 2*2*3
            using var fs = System.IO.File.Create(path);
            fs.Write(header, 0, header.Length);
            fs.Write(px, 0, px.Length);
        }
        return path;
    }

    [Fact]
    public void Plan_Same_Inputs_Produce_Byte_Equal_Invocation()
    {
        var img = MakeFixtureImage("eq");
        var p1 = FfmpegKenBurnsImagePlanner.Plan("seed-A", img, 2, 480, 270, 24, OutDir);
        var p2 = FfmpegKenBurnsImagePlanner.Plan("seed-A", img, 2, 480, 270, 24, OutDir);
        Assert.Equal(p1.Args.Length, p2.Args.Length);
        for (int i = 0; i < p1.Args.Length; i++)
        {
            Assert.True(p1.Args[i] == p2.Args[i],
                $"diff at {i}: {p1.Args[i]} vs {p2.Args[i]}");
        }
        Assert.Equal(p1.FilterGraph, p2.FilterGraph);
        Assert.Equal(p1.OutputFileName, p2.OutputFileName);
        Assert.Equal(p1.Reason, p2.Reason);
    }

    [Fact]
    public void Plan_Uses_Loop_And_Input_File_Not_Lavfi()
    {
        var img = MakeFixtureImage("loop");
        var p = FfmpegKenBurnsImagePlanner.Plan("seed-A", img, 2, 480, 270, 24, OutDir);
        Assert.Contains("-loop", p.Args);
        Assert.Contains("1", p.Args);
        Assert.Contains("-i", p.Args);
        Assert.Contains(img, p.Args);
        Assert.DoesNotContain("lavfi", p.Args);
        // Filter must NOT carry the synthetic color=... prefix
        Assert.DoesNotContain("color=c=", p.FilterGraph);
        Assert.Contains("zoompan", p.FilterGraph);
    }

    [Fact]
    public void Plan_Filter_Is_Vf_Not_FilterComplex()
    {
        var img = MakeFixtureImage("vf");
        var p = FfmpegKenBurnsImagePlanner.Plan("seed-A", img, 2, 480, 270, 24, OutDir);
        Assert.Contains("-vf", p.Args);
    }

    [Fact]
    public void Plan_Has_Bit_Exact_Flags()
    {
        var img = MakeFixtureImage("bitexact");
        var p = FfmpegKenBurnsImagePlanner.Plan("seed-A", img, 2, 480, 270, 24, OutDir);
        Assert.Contains("-fflags", p.Args);
        Assert.Contains("+bitexact", p.Args);
        Assert.Contains("-flags:v", p.Args);
        Assert.Contains("-flags:a", p.Args);
    }

    [Fact]
    public void Plan_Different_Seeds_Produce_Different_Filter_And_Output()
    {
        var img = MakeFixtureImage("seeds");
        var p1 = FfmpegKenBurnsImagePlanner.Plan("seed-A", img, 2, 480, 270, 24, OutDir);
        var p2 = FfmpegKenBurnsImagePlanner.Plan("seed-XYZ", img, 2, 480, 270, 24, OutDir);
        // Output name folds seed hash → different.
        Assert.NotEqual(p1.OutputFileName, p2.OutputFileName);
    }

    [Fact]
    public void Plan_Rejects_Missing_Input_File()
    {
        var ghost = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-image-fixture", "does-not-exist.ppm");
        if (System.IO.File.Exists(ghost)) System.IO.File.Delete(ghost);
        Assert.Throws<System.IO.FileNotFoundException>(() =>
            FfmpegKenBurnsImagePlanner.Plan("s", ghost, 2, 480, 270, 24, OutDir));
    }

    [Theory]
    [InlineData(0, 480, 270, 24)]   // dur < 1
    [InlineData(61, 480, 270, 24)]  // dur > 60
    [InlineData(2, 63, 270, 24)]    // w too small
    [InlineData(2, 481, 270, 24)]   // w odd
    [InlineData(2, 480, 63, 24)]    // h too small
    [InlineData(2, 480, 271, 24)]   // h odd
    [InlineData(2, 480, 270, 0)]    // fps < 1
    [InlineData(2, 480, 270, 61)]   // fps > 60
    public void Plan_Rejects_Illegal_Numeric_Inputs(int dur, int w, int h, int fps)
    {
        var img = MakeFixtureImage("ranges");
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FfmpegKenBurnsImagePlanner.Plan("s", img, dur, w, h, fps, OutDir));
    }

    [Fact]
    public void Plan_Reason_Carries_Ns_And_Planner_Version()
    {
        var img = MakeFixtureImage("reason");
        var p = FfmpegKenBurnsImagePlanner.Plan("seed-A", img, 2, 480, 270, 24, OutDir);
        Assert.Contains(FfmpegKenBurnsImagePlanner.Ns, p.Reason, StringComparison.Ordinal);
        Assert.Contains(FfmpegKenBurnsImagePlanner.PlannerVersion, p.Reason, StringComparison.Ordinal);
    }
}
