// P2.12 Addendum LIVE — env-gated end-to-end attestation across all
// 13 canonical stories. NOT in Vow-11 charter (`Live` namespace).
// Skipped silently when `RUN_REAL_PHASE2` is not set.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.FirstOutput;
using SharedLibrary.PhaseAcceptance;
using SharedLibrary.PhaseAcceptance.Live;
using SharedLibrary.Receipts;
using Xunit;
using Xunit.Abstractions;

namespace IntegrationTests.PhaseAcceptance.Live;

[Trait("Phase", "Phase2-P2.12-RealOutputAttestation-Live")]
public sealed class Phase2RealOutputAttestationRunnerLiveTests
{
    public const string Ns = "cinema.phase2.real-output-attestation.live";

    private readonly ITestOutputHelper _output;

    public Phase2RealOutputAttestationRunnerLiveTests(ITestOutputHelper output)
        => _output = output;

    [Fact(DisplayName = Ns + " | all 13 stories end-to-end on Blender-equipped box")]
    public void Live_All_13_E2E()
    {
        var flag = Environment.GetEnvironmentVariable(
            Phase2RealOutputAttestationRunner.EnvFlag);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // operator did not opt-in; silent skip

        var blender = Environment.GetEnvironmentVariable(
            Phase2RealOutputAttestationRunner.EnvBlenderExe);
        var ffmpeg  = Environment.GetEnvironmentVariable(
            Phase2RealOutputAttestationRunner.EnvFfmpegExe);
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(Ns + "|BCP_BLENDER_EXE missing/invalid");
        if (string.IsNullOrWhiteSpace(ffmpeg)  || !File.Exists(ffmpeg))
            throw new InvalidOperationException(Ns + "|BCP_FFMPEG_EXE missing/invalid");

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");

        var parentSeal = Phase2AcceptanceMatrix.Plan().AcceptanceHashHex;

        var result = Phase2RealOutputAttestationRunner.Invoke(
            blenderExeAbsPath:        blender!,
            ffmpegExeAbsPath:         ffmpeg!,
            repoRootAbsPath:          dir.FullName,
            perStepTimeout:           TimeSpan.FromMinutes(20),
            parentAcceptanceHashHex:  parentSeal,
            operatorId:               Environment.UserName ?? "operator",
            blenderVersion:           "5.1.1",
            ffmpegVersion:            "8.1",
            hostMachineLabel:         Environment.MachineName ?? "unknown",
            generatedAtUtcIso:        DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            signD:                    2753,
            signE:                    17,
            signN:                    3233);

        foreach (var s in result.PerStory)
            _output.WriteLine($"{s.StoryId}|ok={s.Success}|shots={s.ShotsSucceeded}/{s.ShotsAttempted}|mux={s.MuxSuccess}|bytes={s.FinalMp4Bytes}|hash={s.FinalMp4Blake2bHex[..Math.Min(16,s.FinalMp4Blake2bHex.Length)]}");
        _output.WriteLine($"signed-receipt|{result.SignedReceiptAbsPath}");

        result.Should().NotBeNull();
        result.AllSucceeded.Should().BeTrue(result.Reason);
        result.StoryCount.Should().Be(13);
        result.PerStory.Length.Should().Be(13);
        result.PerStory.All(s => s.Success).Should().BeTrue();
        File.Exists(result.SignedReceiptAbsPath).Should().BeTrue();
    }
}
