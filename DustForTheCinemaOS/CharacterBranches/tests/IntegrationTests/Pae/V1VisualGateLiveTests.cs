// Bharat Cinema OS - Phase E1.4 V1 Visual Gate (LIVE).
//
// Charter discipline:
//   * Class name contains "Live" so the standard charter filter
//     (`FullyQualifiedName!~Live`) excludes it from normal runs.
//   * Requires real Blender executable (BLENDER_EXE env var, or
//     default Windows install path).
//   * Requires opt-in env RUN_REAL_RENDER=1.
//
// What it proves:
//   * The deterministic Python emitter, executed under a real
//     Blender, produces an actual PNG of Krishna's naked
//     stickfigure mannequin (V1 visible artefact).
//   * The PNG bytes are content-addressed via Blake2b-256 and
//     wrapped in a signed PCDU RenderArtifact node parented to
//     the Krishna Character recipe.
//   * The artefact is copied to demo/PCDU/V1/krishna-stickfigure.png
//     for Sreeni's eyes.

using System.Diagnostics;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using Xunit.Abstractions;

namespace IntegrationTests.Pae;

[Trait("Phase", "PAE-E1.4-V1-Live")]
public sealed class V1VisualGateLiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private readonly ITestOutputHelper _o;

    public V1VisualGateLiveTests(ITestOutputHelper o) { _o = o; }

    [Fact]
    public void Krishna_stickfigure_renders_under_real_blender()
    {
        RenderCharacterUnderBlender(CharacterRecipe.Krishna(42), "krishna");
    }

    [Fact]
    public void Arjuna_stickfigure_renders_under_real_blender()
    {
        RenderCharacterUnderBlender(CharacterRecipe.Arjuna(42), "arjuna");
    }

    [Fact]
    public void Combined_manifest_persists_both_recipes_and_artifacts()
    {
        var optIn = System.Environment.GetEnvironmentVariable("RUN_REAL_RENDER");
        if (optIn != "1") { _o.WriteLine("Combined manifest skipped: RUN_REAL_RENDER!=1"); return; }
        var repoRoot = FindRepoRoot();
        var pcduAssets = Path.Combine(repoRoot, "pcdu-assets");
        var demoDir = Path.Combine(repoRoot, "demo", "PCDU", "V1");
        Directory.CreateDirectory(demoDir);

        // Both renders must have already run.
        var kPng = Path.Combine(pcduAssets, "krishna-stickfigure.png");
        var aPng = Path.Combine(pcduAssets, "arjuna-stickfigure.png");
        File.Exists(kPng).Should().BeTrue();
        File.Exists(aPng).Should().BeTrue();

        var kHash = HexHash(File.ReadAllBytes(kPng));
        var aHash = HexHash(File.ReadAllBytes(aPng));

        var (krishnaNode, _) = CharacterRecipe.Mint(CharacterRecipe.Krishna(42), D, E, N);
        var (arjunaNode,  _) = CharacterRecipe.Mint(CharacterRecipe.Arjuna(42),  D, E, N);

        // Manifest node = PcduKind.Memory, parented to both characters,
        // payload contains both pngs' hashes + a stable gate id.
        var payload = "{"
            + "\"schema\":\"rcos.pae.v1.manifest.v1\","
            + "\"gate\":\"V1\","
            + "\"krishna\":{\"recipe\":\"" + krishnaNode.NodeId + "\",\"png\":\"" + kHash + "\"},"
            + "\"arjuna\":{\"recipe\":\"" + arjunaNode.NodeId + "\",\"png\":\"" + aHash + "\"}"
            + "}";
        var parents = new[] { krishnaNode.NodeId, arjunaNode.NodeId };
        var manifest = PcduSigner.Mint(PcduKind.Memory, parents, payload, "gate=V1|k=" + kHash + "|a=" + aHash, D, E, N);
        PcduSigner.Verify(manifest, E, N).Should().BeTrue();

        var storeRoot = Path.Combine(pcduAssets, "store");
        var store = new PcduStore(storeRoot, E, N);
        store.Put(krishnaNode); store.Put(arjunaNode); store.Put(manifest);

        // Sanity: walk ancestors of manifest -> 2 recipes reachable.
        var anc = store.WalkAncestors(manifest.NodeId);
        anc.Should().Contain(krishnaNode.NodeId);
        anc.Should().Contain(arjunaNode.NodeId);

        // Write a human-readable manifest sidecar for demo dir.
        var manifestPath = Path.Combine(demoDir, "v1-manifest.json");
        File.WriteAllText(manifestPath, "{\n"
            + "  \"manifestNodeId\": \"" + manifest.NodeId + "\",\n"
            + "  \"krishnaRecipe\": \"" + krishnaNode.NodeId + "\",\n"
            + "  \"arjunaRecipe\":  \"" + arjunaNode.NodeId + "\",\n"
            + "  \"krishnaPngBlake2b\": \"" + kHash + "\",\n"
            + "  \"arjunaPngBlake2b\":  \"" + aHash + "\"\n"
            + "}\n");
        _o.WriteLine("V1 combined manifest NodeId: " + manifest.NodeId);
        _o.WriteLine("Wrote " + manifestPath);
    }

    private void RenderCharacterUnderBlender(CharacterRecipeInput input, string slug)
    {
        var optIn = System.Environment.GetEnvironmentVariable("RUN_REAL_RENDER");
        if (optIn != "1")
        {
            _o.WriteLine($"V1 visual gate skipped for {slug}: set RUN_REAL_RENDER=1.");
            return;
        }

        var blender = System.Environment.GetEnvironmentVariable("BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender))
            blender = @"C:\Program Files\Blender Foundation\blender.exe";
        File.Exists(blender).Should().BeTrue($"Blender not found at {blender}");

        var repoRoot = FindRepoRoot();
        var pcduAssets = Path.Combine(repoRoot, "pcdu-assets");
        Directory.CreateDirectory(pcduAssets);
        var demoDir = Path.Combine(repoRoot, "demo", "PCDU", "V1");
        Directory.CreateDirectory(demoDir);

        var blendPath = Path.Combine(pcduAssets, slug + ".blend");
        var pngPath   = Path.Combine(pcduAssets, slug + "-stickfigure.png");

        var (node, _) = CharacterRecipe.Mint(input, D, E, N);
        var proportions = HumanoidProportionsKernel.Derive(input.Seed);
        var script = HumanoidStickfigureRender.Emit(
            proportions, input.Seed,
            blendPath.Replace("\\", "/"),
            pngPath.Replace("\\", "/"));

        var scriptPath = Path.Combine(pcduAssets, slug + "-render.py");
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
        proc.WaitForExit(120_000).Should().BeTrue("Blender did not exit within 120s");
        _o.WriteLine($"[{slug}] Blender exit code: {proc.ExitCode}");
        var so = stdout.Length > 800 ? stdout.Substring(stdout.Length - 800) : stdout;
        _o.WriteLine(so);
        if (proc.ExitCode != 0) _o.WriteLine("STDERR: " + stderr);
        proc.ExitCode.Should().Be(0);

        File.Exists(pngPath).Should().BeTrue();
        var pngBytes = File.ReadAllBytes(pngPath);
        pngBytes.Length.Should().BeGreaterThan(1024);
        pngBytes[0].Should().Be(0x89);
        pngBytes[1].Should().Be((byte)'P');
        pngBytes[2].Should().Be((byte)'N');
        pngBytes[3].Should().Be((byte)'G');

        var pngHash = HexHash(pngBytes);
        var payload = "{"
            + "\"schema\":\"rcos.pae.render-artifact.v1\","
            + "\"name\":\"" + slug + "-stickfigure\","
            + "\"format\":\"png\","
            + "\"width\":512,\"height\":512,"
            + "\"byteLength\":" + pngBytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ","
            + "\"hashBlake2b\":\"" + pngHash + "\""
            + "}";
        var artifact = PcduSigner.Mint(
            PcduKind.RenderArtifact,
            new[] { node.NodeId },
            payload,
            $"{slug}|gate=V1|hash={pngHash}",
            D, E, N);
        PcduSigner.Verify(artifact, E, N).Should().BeTrue();

        var storeRoot = Path.Combine(pcduAssets, "store");
        var store = new PcduStore(storeRoot, E, N);
        store.Put(node); store.Put(artifact);

        var demoPng = Path.Combine(demoDir, slug + "-stickfigure.png");
        File.Copy(pngPath, demoPng, overwrite: true);
        _o.WriteLine($"[{slug}] demo: {demoPng}");
        _o.WriteLine($"[{slug}] recipe NodeId: {node.NodeId}");
        _o.WriteLine($"[{slug}] artifact NodeId: {artifact.NodeId}");
        _o.WriteLine($"[{slug}] png blake2b: {pngHash}");
    }

    private static string HexHash(byte[] bytes) => ToHex(Blake2bHash.Hash(bytes, 32).Digest);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new System.IO.DirectoryNotFoundException("Could not locate repo root (BharatContentPipelineV3.slnx).");
    }

    private static string ToHex(byte[] b)
    {
        var c = new char[b.Length * 2];
        const string h = "0123456789abcdef";
        for (int i = 0; i < b.Length; i++)
        {
            c[i*2]   = h[b[i] >> 4];
            c[i*2+1] = h[b[i] & 0xF];
        }
        return new string(c);
    }
}
