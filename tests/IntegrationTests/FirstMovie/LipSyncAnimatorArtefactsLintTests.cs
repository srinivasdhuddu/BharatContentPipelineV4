// KAN-20 — LipSyncAnimatorService artefacts lint.
//
// File-grep style. The sidecar is Python (no compile-time dependency from the
// .NET test host), so we lint the artefacts that prove the deliverable shipped:
//
//   • src/LipSyncAnimatorService/{app.py, Dockerfile, requirements.txt, README.md}
//   • app.py exposes /healthz + /api/animator/animate matching the contract
//     consumed by FirstMovieRenderer (KAN-17).
//   • docker-compose has the lipsyncanimatorservice service with NVIDIA GPU
//     reservation + healthcheck and apigateway depends on it.
//   • ocelot.json routes /api/animator/{everything} → lipsyncanimatorservice.

using System.IO;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class LipSyncAnimatorArtefactsLintTests
{
    private static readonly string Repo =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    public static TheoryData<string> RequiredFiles => new()
    {
        "src/LipSyncAnimatorService/app.py",
        "src/LipSyncAnimatorService/Dockerfile",
        "src/LipSyncAnimatorService/requirements.txt",
        "src/LipSyncAnimatorService/README.md",
    };

    [Theory]
    [MemberData(nameof(RequiredFiles))]
    public void RequiredFile_Exists(string relative)
    {
        var p = Path.Combine(Repo, relative.Replace('/', Path.DirectorySeparatorChar));
        File.Exists(p).Should().BeTrue($"KAN-20 requires {relative}");
    }

    [Fact]
    public void App_Exposes_HealthAndAnimateRoutes()
    {
        var app = File.ReadAllText(Path.Combine(Repo, "src/LipSyncAnimatorService/app.py"));
        app.Should().Contain("\"/healthz\"");
        app.Should().Contain("\"/api/animator/animate\"")
            .And.Contain("\"/api/animator/healthz\"",
                "the gateway routes /api/animator/{everything} straight through " +
                "to the sidecar without a path rewrite (KAN-17 contract)");
        app.Should().Contain("\"/animate\"",
            "DoD #2 spells the bare path; both prefixed and unprefixed must work");
    }

    [Fact]
    public void App_Accepts_BothPathAndUrlInputs()
    {
        var app = File.ReadAllText(Path.Combine(Repo, "src/LipSyncAnimatorService/app.py"));
        // KAN-20 DoD literal wording uses keyframeUrl + voiceUrl; FirstMovieRenderer
        // (KAN-17) sends keyframePath + voicePath. The sidecar must accept both.
        app.Should().Contain("keyframePath").And.Contain("keyframeUrl");
        app.Should().Contain("voicePath").And.Contain("voiceUrl");
    }

    [Fact]
    public void App_Returns_VideoPath_And_Sha256()
    {
        var app = File.ReadAllText(Path.Combine(Repo, "src/LipSyncAnimatorService/app.py"));
        // Contract consumed by FirstMovieRenderer's AnimatorEnvelope/AnimatorData.
        app.Should().Contain("\"videoPath\"");
        app.Should().Contain("\"sha256\"");
        app.Should().Contain("\"durationSec\"");
    }

    [Fact]
    public void App_Healthz_Reports_GpuAvailability_And_Backend()
    {
        var app = File.ReadAllText(Path.Combine(Repo, "src/LipSyncAnimatorService/app.py"));
        app.Should().Contain("\"gpu_available\"");
        app.Should().Contain("\"model_loaded\"");
        app.Should().Contain("\"backend\"");
    }

    [Fact]
    public void Dockerfile_Uses_CudaBase()
    {
        var df = File.ReadAllText(Path.Combine(Repo, "src/LipSyncAnimatorService/Dockerfile"));
        df.Should().Contain("nvidia/cuda")
            .And.Contain("EXPOSE 8080")
            .And.Contain("uvicorn");
    }

    [Fact]
    public void Compose_Has_LipSyncService_With_Gpu()
    {
        var compose = File.ReadAllText(Path.Combine(Repo, "docker-compose.yml"));
        compose.Should().Contain("lipsyncanimatorservice:");
        compose.Should().Contain("\"5023:8080\"");
        compose.Should().Contain("driver: nvidia",
            "GPU reservation is required for Wav2Lip inference (KAN-20 DoD #1)");
        compose.Should().Contain("LIPSYNC_BACKEND",
            "backend pluggability is part of the story description");
    }

    [Fact]
    public void Compose_ApiGateway_DependsOn_LipSyncService()
    {
        var compose = File.ReadAllText(Path.Combine(Repo, "docker-compose.yml"));
        // The depends_on block for apigateway should reference the new service
        // so cluster boot is correct. Cheap textual proximity check.
        var apigatewayBlock = ExtractServiceBlock(compose, "apigateway:");
        apigatewayBlock.Should().Contain("lipsyncanimatorservice:",
            "apigateway must depend on lipsyncanimatorservice for ocelot routing");
    }

    [Fact]
    public void Ocelot_Has_AnimatorRoute()
    {
        var ocelot = File.ReadAllText(Path.Combine(Repo, "src/ApiGateway/ocelot.json"));
        ocelot.Should().Contain("/api/animator/{everything}");
        ocelot.Should().Contain("\"lipsyncanimatorservice\"");
    }

    private static string ExtractServiceBlock(string compose, string serviceHeader)
    {
        var idx = compose.IndexOf(serviceHeader, StringComparison.Ordinal);
        if (idx < 0) return string.Empty;
        // Take a generous window after the service header — depends_on lives
        // within the first ~3 KB of any service block in this compose file.
        var len = Math.Min(compose.Length - idx, 3000);
        return compose.Substring(idx, len);
    }
}
