// Bharat Cinema OS - Phase E2.4 V3 visual gate (LIVE).
//
// Live in class name -> excluded by charter filter.
// Requires RUN_REAL_RENDER=1 + BLENDER_EXE (default Windows path).
//
// Drives real Blender to render demo/PCDU/V3/kurukshetra-establishing.png
// from the deterministic emitter; mints + signs + stores the
// RenderArtifact PCDU child of the Kurukshetra World recipe.

using System.Diagnostics;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using Xunit.Abstractions;

namespace IntegrationTests.Penv;

[Trait("Phase", "PENV-V3-Live")]
public sealed class V3KurukshetraGateLiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private readonly ITestOutputHelper _o;
    public V3KurukshetraGateLiveTests(ITestOutputHelper o) { _o = o; }

    [Fact]
    public void Kurukshetra_renders_under_real_blender()
    {
        var optIn = System.Environment.GetEnvironmentVariable("RUN_REAL_RENDER");
        if (optIn != "1") { _o.WriteLine("V3 gate skipped: RUN_REAL_RENDER!=1"); return; }

        var blender = System.Environment.GetEnvironmentVariable("BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender)) blender = @"C:\Program Files\Blender Foundation\blender.exe";
        File.Exists(blender).Should().BeTrue();

        var repoRoot = FindRepoRoot();
        var pcduAssets = Path.Combine(repoRoot, "pcdu-assets");
        Directory.CreateDirectory(pcduAssets);
        var demoDir = Path.Combine(repoRoot, "demo", "PCDU", "V3");
        Directory.CreateDirectory(demoDir);

        var blendPath = Path.Combine(pcduAssets, "kurukshetra.blend");
        var pngPath   = Path.Combine(pcduAssets, "kurukshetra-establishing.png");

        var (worldNode, _) = KurukshetraRecipe.Mint(42, D, E, N);
        var proportions = BattlefieldProportionsKernel.Derive(42);
        var script = KurukshetraEstablishingRender.Emit(
            proportions, 42,
            blendPath.Replace("\\", "/"),
            pngPath.Replace("\\", "/"));
        var scriptPath = Path.Combine(pcduAssets, "kurukshetra-render.py");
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
        proc.WaitForExit(180_000).Should().BeTrue("Blender did not exit within 180s");
        _o.WriteLine("Blender exit: " + proc.ExitCode);
        var so = stdout.Length > 1500 ? stdout.Substring(stdout.Length - 1500) : stdout;
        _o.WriteLine(so);
        if (proc.ExitCode != 0) _o.WriteLine("STDERR: " + stderr);
        proc.ExitCode.Should().Be(0);

        File.Exists(pngPath).Should().BeTrue();
        var bytes = File.ReadAllBytes(pngPath);
        bytes.Length.Should().BeGreaterThan(1024);
        bytes[0].Should().Be(0x89);
        bytes[1].Should().Be((byte)'P');

        var hash = ToHex(Blake2bHash.Hash(bytes, 32).Digest);
        var payload = "{"
            + "\"schema\":\"rcos.penv.render-artifact.v1\","
            + "\"name\":\"kurukshetra-establishing\","
            + "\"format\":\"png\","
            + "\"width\":1024,\"height\":576,"
            + "\"byteLength\":" + bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ","
            + "\"hashBlake2b\":\"" + hash + "\""
            + "}";
        var artifact = PcduSigner.Mint(PcduKind.RenderArtifact, new[] { worldNode.NodeId }, payload,
            "kurukshetra|gate=V3|hash=" + hash, D, E, N);
        PcduSigner.Verify(artifact, E, N).Should().BeTrue();

        var store = new PcduStore(Path.Combine(pcduAssets, "store"), E, N);
        store.Put(worldNode); store.Put(artifact);

        var demoPng = Path.Combine(demoDir, "kurukshetra-establishing.png");
        File.Copy(pngPath, demoPng, overwrite: true);
        _o.WriteLine("V3 demo: " + demoPng);
        _o.WriteLine("World recipe NodeId : " + worldNode.NodeId);
        _o.WriteLine("Artifact NodeId      : " + artifact.NodeId);
        _o.WriteLine("PNG blake2b256       : " + hash);
        _o.WriteLine("PNG bytes            : " + bytes.Length);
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
        for (int i = 0; i < b.Length; i++) { c[i*2] = h[b[i] >> 4]; c[i*2+1] = h[b[i] & 0xF]; }
        return new string(c);
    }
}
