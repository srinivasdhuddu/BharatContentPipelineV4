// P2.7 — Live half tests. NOT in Vow-11 charter
// (FullyQualifiedName contains "Live"). Gated on env
// `RUN_REAL_BLENDER=1` + `BCP_BLENDER_EXE` pointing to the
// blender 5.1 executable on a Blender-equipped host.

using System;
using System.IO;
using FluentAssertions;
using SharedLibrary.RenderDispatch;
using SharedLibrary.RenderDispatch.Live;
using Xunit;

namespace IntegrationTests.RenderDispatch.Live;

[Trait("Phase", "Phase2-P2.7-RenderDispatch-Live")]
public sealed class BlenderSubprocessDriverLiveTests
{
    public const string Ns = "cinema.phase2.render-dispatch.live";

    private static bool LiveEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable("RUN_REAL_BLENDER"),
                      "1", StringComparison.Ordinal);

    private static string BlenderExe() =>
        Environment.GetEnvironmentVariable("BCP_BLENDER_EXE") ?? string.Empty;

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

    [Fact(DisplayName = Ns + " | Live T01-shot-0 invokes blender + writes mp4 (RUN_REAL_BLENDER=1)")]
    public void Invoke_T01_Shot0()
    {
        if (!LiveEnabled()) return; // skipped silently when env not set
        var exe = BlenderExe();
        File.Exists(exe).Should().BeTrue(Ns + "|exe-missing|" + exe);

        var plan = BlenderShotDispatchMatrix.Plan("T01", 0);
        var res  = BlenderSubprocessDriver.Invoke(
            plan, exe, RepoRoot(), TimeSpan.FromMinutes(10));

        res.Success.Should().BeTrue(res.Reason + " | err: " + res.StdErrTail);
        res.OutputExists.Should().BeTrue();
        res.OutputBytes.Should().BeGreaterThan(0);
    }
}
