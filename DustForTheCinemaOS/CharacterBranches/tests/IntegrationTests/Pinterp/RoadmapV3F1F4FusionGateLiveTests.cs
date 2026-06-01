// Bharat Cinema OS - Roadmap V3 Gate (LIVE).
//
// E5.1 + E5.2: Render two mp4 outputs (F1 Full-3D, F4 NPR
// cel-shaded) from the SAME PCDU set:
//   Character (Krishna) + World (Kurukshetra) + Performance (walk).
// Each format renders a PNG sequence via Blender; external ffmpeg
// muxes the PNGs into mp4. Mint signed RenderArtifact PCDU
// children of the Performance node, tagged by format.
//
// "Live" in class name -> excluded by charter filter. Requires
// RUN_REAL_RENDER=1 + BLENDER_EXE + BCP_FFMPEG_EXE (or default).

using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pinterp.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using Xunit.Abstractions;

namespace IntegrationTests.Pinterp;

[Trait("Phase", "ROADMAP-V3-Live")]
public sealed class RoadmapV3F1F4FusionGateLiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private readonly ITestOutputHelper _o;
    public RoadmapV3F1F4FusionGateLiveTests(ITestOutputHelper o) { _o = o; }

    [Fact]
    public void Same_pcdu_renders_F1_and_F4_mp4_under_real_blender()
    {
        var optIn = System.Environment.GetEnvironmentVariable("RUN_REAL_RENDER");
        if (optIn != "1") { _o.WriteLine("Roadmap V3 gate skipped: RUN_REAL_RENDER!=1"); return; }
        var blender = System.Environment.GetEnvironmentVariable("BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender)) blender = @"C:\Program Files\Blender Foundation\blender.exe";
        File.Exists(blender).Should().BeTrue();
        var ffmpeg = System.Environment.GetEnvironmentVariable("BCP_FFMPEG_EXE");
        if (string.IsNullOrWhiteSpace(ffmpeg)) ffmpeg = @"C:\ffmpeg\ffmpeg-8.1-full_build\bin\ffmpeg.exe";
        File.Exists(ffmpeg).Should().BeTrue("ffmpeg required");

        var repoRoot = FindRepoRoot();
        var pcduAssets = Path.Combine(repoRoot, "pcdu-assets");
        Directory.CreateDirectory(pcduAssets);
        var demoDir = Path.Combine(repoRoot, "demo", "PCDU", "ROADMAP-V3");
        Directory.CreateDirectory(demoDir);

        var (krishna, _) = CharacterRecipe.Mint(CharacterRecipe.Krishna(7), D, E, N);
        var cp = HumanoidProportionsKernel.Derive(7);
        var (kuru, _) = KurukshetraRecipe.Mint(42, D, E, N);
        var ep = BattlefieldProportionsKernel.Derive(42);
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var (perf, walk, cam) = PerformancePlan.Mint(krishna, cp, kuru, ep, beat, 99, D, E, N);

        const int frameCount = 48;
        const int fps = 24;

        var artifacts = new System.Collections.Generic.List<PcduNode>();
        var formats = new[] { "F1", "F4" };
        foreach (var tag in formats)
        {
            var lower = tag.ToLowerInvariant();
            var blendPath = Path.Combine(pcduAssets, $"krishna-kuru-{lower}.blend");
            var seqDir = Path.Combine(pcduAssets, $"{lower}-seq");
            if (Directory.Exists(seqDir)) Directory.Delete(seqDir, recursive: true);
            Directory.CreateDirectory(seqDir);
            var mp4Path = Path.Combine(pcduAssets, $"krishna-kuru-{lower}.mp4");
            if (File.Exists(mp4Path)) File.Delete(mp4Path);

            string script = tag == "F1"
                ? F1FullThreeDMp4Emitter.Emit(cp, 7, ep, 42, walk, cam,
                    blendPath.Replace("\\", "/"), seqDir.Replace("\\", "/"),
                    frameStart: 1, frameEnd: frameCount, fps: fps)
                : F4NprMp4Emitter.Emit(cp, 7, ep, 42, walk, cam,
                    blendPath.Replace("\\", "/"), seqDir.Replace("\\", "/"),
                    frameStart: 1, frameEnd: frameCount, fps: fps);
            var scriptPath = Path.Combine(pcduAssets, $"krishna-kuru-{lower}.py");
            File.WriteAllText(scriptPath, script);
            RunBlender(blender, repoRoot, scriptPath, tag);

            var pngs = Directory.GetFiles(seqDir, "frame_*.png")
                .OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            _o.WriteLine($"{tag} produced {pngs.Count} PNG frames");
            pngs.Count.Should().BeGreaterOrEqualTo(frameCount);

            RunFfmpeg(ffmpeg, seqDir, mp4Path, fps, tag);
            File.Exists(mp4Path).Should().BeTrue();
            var bytes = File.ReadAllBytes(mp4Path);
            bytes.Length.Should().BeGreaterThan(10_000);

            var hash = ToHex(Blake2bHash.Hash(bytes, 32).Digest);
            var payload = "{"
                + "\"schema\":\"rcos.pinterp.mp4-artifact.v1\","
                + "\"format\":\"" + tag + "\","
                + "\"name\":\"krishna-kuru-" + lower + "\","
                + "\"container\":\"mp4\",\"codec\":\"h264\","
                + "\"frames\":" + frameCount + ",\"fps\":" + fps + ","
                + "\"width\":1024,\"height\":576,"
                + "\"byteLength\":" + bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ","
                + "\"hashBlake2b\":\"" + hash + "\""
                + "}";
            var art = PcduSigner.Mint(
                PcduKind.RenderArtifact,
                new[] { perf.NodeId },
                payload, "roadmap-v3|format=" + tag + "|hash=" + hash, D, E, N);
            PcduSigner.Verify(art, E, N).Should().BeTrue();
            artifacts.Add(art);

            File.Copy(mp4Path, Path.Combine(demoDir, $"krishna-kuru-{lower}.mp4"), overwrite: true);
            if (pngs.Count > 0)
                File.Copy(pngs[0], Path.Combine(demoDir, $"krishna-kuru-{lower}-thumb.png"), overwrite: true);
            _o.WriteLine($"{tag} mp4 bytes={bytes.Length} blake2b={hash}");
            _o.WriteLine($"{tag} Artifact NodeId: {art.NodeId}");
        }

        var store = new PcduStore(Path.Combine(pcduAssets, "store"), E, N);
        store.Put(krishna); store.Put(kuru); store.Put(perf);
        foreach (var a in artifacts) store.Put(a);

        _o.WriteLine("Krishna NodeId    : " + krishna.NodeId);
        _o.WriteLine("Kurukshetra NodeId: " + kuru.NodeId);
        _o.WriteLine("Performance NodeId: " + perf.NodeId);

        artifacts.Count.Should().Be(2);
        artifacts[0].ParentIds[0].Should().Be(perf.NodeId);
        artifacts[1].ParentIds[0].Should().Be(perf.NodeId);
        artifacts[0].NodeId.Should().NotBe(artifacts[1].NodeId);
    }

    private void RunBlender(string blender, string cwd, string scriptPath, string tag)
    {
        var psi = new ProcessStartInfo
        {
            FileName = blender,
            Arguments = "--background --factory-startup --python \"" + scriptPath + "\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = cwd,
        };
        using var proc = Process.Start(psi)!;
        var soutTask = proc.StandardOutput.ReadToEndAsync();
        var serrTask = proc.StandardError.ReadToEndAsync();
        proc.WaitForExit(600_000).Should().BeTrue(tag + " Blender did not exit within 600s");
        var stdout = soutTask.GetAwaiter().GetResult();
        var stderr = serrTask.GetAwaiter().GetResult();
        _o.WriteLine(tag + " Blender exit: " + proc.ExitCode);
        var tail = stdout.Length > 1000 ? stdout.Substring(stdout.Length - 1000) : stdout;
        _o.WriteLine(tag + " STDOUT tail: " + tail);
        if (proc.ExitCode != 0) _o.WriteLine(tag + " STDERR: " + stderr);
        proc.ExitCode.Should().Be(0);
    }

    private void RunFfmpeg(string ffmpeg, string seqDir, string outMp4, int fps, string tag)
    {
        var pattern = Path.Combine(seqDir, "frame_%04d.png");
        var args = $"-y -framerate {fps} -i \"{pattern}\" -c:v libx264 -pix_fmt yuv420p -crf 23 \"{outMp4}\"";
        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            Arguments = args,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi)!;
        var soutTask = proc.StandardOutput.ReadToEndAsync();
        var serrTask = proc.StandardError.ReadToEndAsync();
        proc.WaitForExit(180_000).Should().BeTrue(tag + " ffmpeg did not exit within 180s");
        soutTask.GetAwaiter().GetResult();
        var stderr = serrTask.GetAwaiter().GetResult();
        _o.WriteLine(tag + " ffmpeg exit: " + proc.ExitCode);
        if (proc.ExitCode != 0) _o.WriteLine(tag + " ffmpeg STDERR: " + stderr);
        proc.ExitCode.Should().Be(0);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new System.IO.DirectoryNotFoundException("repo root not found");
    }

    private static string ToHex(byte[] b)
    {
        var c = new char[b.Length * 2];
        const string h = "0123456789abcdef";
        for (int i = 0; i < b.Length; i++) { c[i * 2] = h[b[i] >> 4]; c[i * 2 + 1] = h[b[i] & 0xF]; }
        return new string(c);
    }
}
