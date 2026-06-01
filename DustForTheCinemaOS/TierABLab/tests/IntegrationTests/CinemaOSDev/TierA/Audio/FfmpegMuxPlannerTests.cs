// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) tests for the
// FfmpegMuxPlanner.

using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

namespace IntegrationTests.CinemaOSDev.TierA.Audio;

[Trait("Phase", "Dev-D4")]
public sealed class FfmpegMuxPlannerTests
{
    private const string OutDir = "C:/temp/bcp-cinema-mux-test";

    private static string MakeFixture(string label, string ext)
    {
        var dir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-cinema-mux-fixture");
        System.IO.Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, $"fixture-{label}.{ext}");
        if (!System.IO.File.Exists(path))
        {
            System.IO.File.WriteAllBytes(path, new byte[16]);
        }
        return path;
    }

    private static (string v, string voice, string bgm) Fixtures(string lbl) =>
        (MakeFixture($"{lbl}-v", "mp4"),
         MakeFixture($"{lbl}-voice", "wav"),
         MakeFixture($"{lbl}-bgm", "wav"));

    [Fact]
    public void Plan_Same_Inputs_Produce_Byte_Equal_Invocation()
    {
        var (v, voice, bgm) = Fixtures("eq");
        var p1 = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        var p2 = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        Assert.Equal(p1.Args.Length, p2.Args.Length);
        for (int i = 0; i < p1.Args.Length; i++)
        {
            Assert.True(p1.Args[i] == p2.Args[i],
                $"diff at {i}: {p1.Args[i]} vs {p2.Args[i]}");
        }
        Assert.Equal(p1.FilterGraph, p2.FilterGraph);
        Assert.Equal(p1.OutputFileName, p2.OutputFileName);
    }

    [Fact]
    public void Plan_Has_Three_Input_Flags()
    {
        var (v, voice, bgm) = Fixtures("inputs");
        var p = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        // exactly three -i tokens
        int iCount = 0;
        foreach (var a in p.Args)
        {
            if (a == "-i") iCount++;
        }
        Assert.Equal(3, iCount);
        Assert.Contains(v, p.Args);
        Assert.Contains(voice, p.Args);
        Assert.Contains(bgm, p.Args);
    }

    [Fact]
    public void Plan_Filter_Contains_Amix_And_Shortest()
    {
        var (v, voice, bgm) = Fixtures("amix");
        var p = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        Assert.Contains("amix=inputs=2", p.FilterGraph);
        Assert.Contains("-filter_complex", p.Args);
        Assert.Contains("-shortest", p.Args);
    }

    [Fact]
    public void Plan_Has_Bit_Exact_Flags()
    {
        var (v, voice, bgm) = Fixtures("bitexact");
        var p = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        Assert.Contains("-fflags", p.Args);
        Assert.Contains("+bitexact", p.Args);
    }

    [Fact]
    public void Plan_Maps_Video_From_First_Input_And_Mixed_Audio()
    {
        var (v, voice, bgm) = Fixtures("maps");
        var p = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        Assert.Contains("0:v", p.Args);
        Assert.Contains("[a]", p.Args);
        Assert.Contains("copy", p.Args);
        Assert.Contains("aac", p.Args);
    }

    [Fact]
    public void Plan_Different_Seeds_Yield_Different_Output_Name()
    {
        var (v, voice, bgm) = Fixtures("seeds");
        var p1 = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        var p2 = FfmpegMuxPlanner.Plan("seed-XYZ", v, voice, bgm, 2, OutDir);
        Assert.NotEqual(p1.OutputFileName, p2.OutputFileName);
    }

    [Fact]
    public void Plan_Rejects_Missing_Video()
    {
        var (_, voice, bgm) = Fixtures("missv");
        var ghost = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-mux-ghost-v.mp4");
        if (System.IO.File.Exists(ghost)) System.IO.File.Delete(ghost);
        Assert.Throws<System.IO.FileNotFoundException>(() =>
            FfmpegMuxPlanner.Plan("s", ghost, voice, bgm, 2, OutDir));
    }

    [Fact]
    public void Plan_Rejects_Missing_Voice()
    {
        var (v, _, bgm) = Fixtures("missvo");
        var ghost = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-mux-ghost-vo.wav");
        if (System.IO.File.Exists(ghost)) System.IO.File.Delete(ghost);
        Assert.Throws<System.IO.FileNotFoundException>(() =>
            FfmpegMuxPlanner.Plan("s", v, ghost, bgm, 2, OutDir));
    }

    [Fact]
    public void Plan_Rejects_Missing_Bgm()
    {
        var (v, voice, _) = Fixtures("missb");
        var ghost = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "bcp-mux-ghost-b.wav");
        if (System.IO.File.Exists(ghost)) System.IO.File.Delete(ghost);
        Assert.Throws<System.IO.FileNotFoundException>(() =>
            FfmpegMuxPlanner.Plan("s", v, voice, ghost, 2, OutDir));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public void Plan_Rejects_Illegal_Duration(int dur)
    {
        var (v, voice, bgm) = Fixtures("dur");
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FfmpegMuxPlanner.Plan("s", v, voice, bgm, dur, OutDir));
    }

    [Fact]
    public void Plan_Reason_Carries_Ns_And_Planner_Version()
    {
        var (v, voice, bgm) = Fixtures("reason");
        var p = FfmpegMuxPlanner.Plan("seed-A", v, voice, bgm, 2, OutDir);
        Assert.Contains(FfmpegMuxPlanner.Ns, p.Reason, StringComparison.Ordinal);
        Assert.Contains(FfmpegMuxPlanner.PlannerVersion, p.Reason, StringComparison.Ordinal);
    }
}
