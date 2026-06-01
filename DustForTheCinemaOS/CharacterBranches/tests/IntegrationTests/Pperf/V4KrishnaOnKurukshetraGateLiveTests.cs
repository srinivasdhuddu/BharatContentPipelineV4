// Bharat Cinema OS - Phase V4 visual gate (LIVE).
//
// Drives real Blender to render Krishna walking on Kurukshetra
// under a cinematic dolly camera. Combines:
//   PCDU Character (krishna) + PCDU World (kurukshetra) +
//   PCDU Performance (walkToward, intensity 0.6, phase 0.0).
//
// Output: demo/PCDU/V4/krishna-on-kurukshetra.png with signed
// RenderArtifact parented to the Performance plan node.
//
// Live in class name -> excluded by charter filter. Requires
// RUN_REAL_RENDER=1 + Blender at default Windows path or
// BLENDER_EXE override.

using System.Diagnostics;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using Xunit.Abstractions;

namespace IntegrationTests.Pperf;

[Trait("Phase", "V4-Live")]
public sealed class V4KrishnaOnKurukshetraGateLiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private readonly ITestOutputHelper _o;
    public V4KrishnaOnKurukshetraGateLiveTests(ITestOutputHelper o) { _o = o; }

    [Fact]
    public void Krishna_walking_across_kurukshetra_renders_under_real_blender()
    {
        var optIn = System.Environment.GetEnvironmentVariable("RUN_REAL_RENDER");
        if (optIn != "1") { _o.WriteLine("V4 gate skipped: RUN_REAL_RENDER!=1"); return; }
        var blender = System.Environment.GetEnvironmentVariable("BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender)) blender = @"C:\Program Files\Blender Foundation\blender.exe";
        File.Exists(blender).Should().BeTrue();

        var repoRoot = FindRepoRoot();
        var pcduAssets = Path.Combine(repoRoot, "pcdu-assets");
        Directory.CreateDirectory(pcduAssets);
        var demoDir = Path.Combine(repoRoot, "demo", "PCDU", "V4");
        Directory.CreateDirectory(demoDir);
        var blendPath = Path.Combine(pcduAssets, "krishna-on-kurukshetra.blend");
        var pngPath = Path.Combine(pcduAssets, "krishna-on-kurukshetra.png");

        var (krishnaNode, _) = CharacterRecipe.Mint(CharacterRecipe.Krishna(7), D, E, N);
        var cp = HumanoidProportionsKernel.Derive(7);
        var (kuruNode, _) = KurukshetraRecipe.Mint(42, D, E, N);
        var ep = BattlefieldProportionsKernel.Derive(42);

        var beat = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var (perfNode, walk, cam) = PerformancePlan.Mint(
            krishnaNode, cp, kuruNode, ep, beat, 99, D, E, N);
        PcduSigner.Verify(perfNode, E, N).Should().BeTrue();

        var script = KurukshetraSceneEmitter.Emit(
            cp, 7, ep, 42, walk, cam,
            blendPath.Replace("\\", "/"),
            pngPath.Replace("\\", "/"),
            renderFrame: 24); // mid-walk
        var scriptPath = Path.Combine(pcduAssets, "krishna-on-kurukshetra.py");
        File.WriteAllText(scriptPath, script);

        var psi = new ProcessStartInfo
        {
            FileName = blender,
            Arguments = "--background --factory-startup --python \"" + scriptPath + "\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = repoRoot,
        };
        using var proc = Process.Start(psi)!;
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(240_000).Should().BeTrue("Blender did not exit within 240s");
        _o.WriteLine("Blender exit: " + proc.ExitCode);
        var tail = stdout.Length > 1500 ? stdout.Substring(stdout.Length - 1500) : stdout;
        _o.WriteLine(tail);
        if (proc.ExitCode != 0) _o.WriteLine("STDERR: " + stderr);
        proc.ExitCode.Should().Be(0);

        File.Exists(pngPath).Should().BeTrue();
        var bytes = File.ReadAllBytes(pngPath);
        bytes.Length.Should().BeGreaterThan(1024);
        bytes[0].Should().Be(0x89);
        bytes[1].Should().Be((byte)'P');

        var hash = ToHex(Blake2bHash.Hash(bytes, 32).Digest);
        var payload = "{"
            + "\"schema\":\"rcos.pperf.render-artifact.v1\","
            + "\"name\":\"krishna-on-kurukshetra\","
            + "\"format\":\"png\","
            + "\"width\":1024,\"height\":576,"
            + "\"renderFrame\":24,"
            + "\"byteLength\":" + bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ","
            + "\"hashBlake2b\":\"" + hash + "\""
            + "}";
        var artifact = PcduSigner.Mint(
            PcduKind.RenderArtifact,
            new[] { perfNode.NodeId },
            payload, "v4|hash=" + hash, D, E, N);
        PcduSigner.Verify(artifact, E, N).Should().BeTrue();

        var store = new PcduStore(Path.Combine(pcduAssets, "store"), E, N);
        store.Put(krishnaNode); store.Put(kuruNode); store.Put(perfNode); store.Put(artifact);

        var demoPng = Path.Combine(demoDir, "krishna-on-kurukshetra.png");
        File.Copy(pngPath, demoPng, overwrite: true);
        _o.WriteLine("V4 demo: " + demoPng);
        _o.WriteLine("Krishna NodeId   : " + krishnaNode.NodeId);
        _o.WriteLine("Kurukshetra NodeId: " + kuruNode.NodeId);
        _o.WriteLine("Performance NodeId: " + perfNode.NodeId);
        _o.WriteLine("Artifact NodeId   : " + artifact.NodeId);
        _o.WriteLine("PNG blake2b       : " + hash);
        _o.WriteLine("PNG bytes         : " + bytes.Length);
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
