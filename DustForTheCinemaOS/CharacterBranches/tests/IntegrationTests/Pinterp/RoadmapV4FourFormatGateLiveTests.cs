// Bharat Cinema OS - Roadmap V4 Gate (LIVE).
//
// V4: Render four mp4 outputs (F1 Full-3D, F4 NPR cel-shaded,
// F18 Toon-Stylised, F25 Child-Imagination) from the SAME PCDU
// set: Character (Krishna) + World (Kurukshetra) +
// Performance (walk). One character, four formats, one
// Performance NodeId parent. Then mint a TelemetryObservation
// PCDU CritiqueReport child under each RenderArtifact so the
// V-gate also exercises E7.1 + E7.2 live.
//
// "Live" in class name -> excluded by charter filter.
// Requires RUN_REAL_RENDER=1 + BLENDER_EXE + BCP_FFMPEG_EXE.
//
// Sreeni eyeballs the four mp4s under demo/PCDU/ROADMAP-V4/.

using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Engagement.V1;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pinterp.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using SharedLibrary.Intelligence.Telemetry.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using Xunit.Abstractions;

namespace IntegrationTests.Pinterp;

[Trait("Phase", "ROADMAP-V4-Live")]
public sealed class RoadmapV4FourFormatGateLiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private readonly ITestOutputHelper _o;
    public RoadmapV4FourFormatGateLiveTests(ITestOutputHelper o) { _o = o; }

    [Fact]
    public void Same_pcdu_renders_F1_F4_F18_F25_mp4_with_telemetry_under_real_blender()
    {
        var optIn = System.Environment.GetEnvironmentVariable("RUN_REAL_RENDER");
        if (optIn != "1") { _o.WriteLine("Roadmap V4 gate skipped: RUN_REAL_RENDER!=1"); return; }
        var blender = System.Environment.GetEnvironmentVariable("BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender)) blender = @"C:\Program Files\Blender Foundation\blender.exe";
        File.Exists(blender).Should().BeTrue();
        var ffmpeg = System.Environment.GetEnvironmentVariable("BCP_FFMPEG_EXE");
        if (string.IsNullOrWhiteSpace(ffmpeg)) ffmpeg = @"C:\ffmpeg\ffmpeg-8.1-full_build\bin\ffmpeg.exe";
        File.Exists(ffmpeg).Should().BeTrue("ffmpeg required");

        var repoRoot = FindRepoRoot();
        var pcduAssets = Path.Combine(repoRoot, "pcdu-assets");
        Directory.CreateDirectory(pcduAssets);
        var demoDir = Path.Combine(repoRoot, "demo", "PCDU", "ROADMAP-V4");
        Directory.CreateDirectory(demoDir);

        var (krishna, _) = CharacterRecipe.Mint(CharacterRecipe.Krishna(7), D, E, N);
        var cp = HumanoidProportionsKernel.Derive(7);
        var (kuru, _) = KurukshetraRecipe.Mint(42, D, E, N);
        var ep = BattlefieldProportionsKernel.Derive(42);
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var (perf, walk, cam) = PerformancePlan.Mint(krishna, cp, kuru, ep, beat, 99, D, E, N);

        const int frameCount = 48;
        const int fps = 24;

        // Pre-compute predicted engagement score under each pack
        // for the actual walk timeline. We project the WalkCycle
        // frames onto a synthetic BeatTensor list (one beat per
        // frame, intent WalkToward, even phase, intensity 0.6).
        var predictTimeline = new System.Collections.Generic.List<BeatTensor>();
        for (int i = 0; i < frameCount; i++)
        {
            double phase = frameCount == 1 ? 0.0 : (double)i / (frameCount - 1);
            predictTimeline.Add(new BeatTensor(BeatIntent.WalkToward, 0.6, phase));
        }
        // Map each format tag -> pack to score it under.
        var packFor = new System.Collections.Generic.Dictionary<string, PolicyPack>
        {
            ["F1"]  = PolicyPacks.Adult,
            ["F4"]  = PolicyPacks.Adult,
            ["F18"] = PolicyPacks.Adult,
            ["F25"] = PolicyPacks.Kids,
        };

        var artifacts  = new System.Collections.Generic.List<PcduNode>();
        var telemetry  = new System.Collections.Generic.List<PcduNode>();
        var formats    = new[] { "F1", "F4", "F18", "F25" };

        foreach (var tag in formats)
        {
            var lower = tag.ToLowerInvariant();
            var blendPath = Path.Combine(pcduAssets, $"krishna-kuru-{lower}.blend");
            var seqDir = Path.Combine(pcduAssets, $"{lower}-seq");
            if (Directory.Exists(seqDir)) Directory.Delete(seqDir, recursive: true);
            Directory.CreateDirectory(seqDir);
            var mp4Path = Path.Combine(pcduAssets, $"krishna-kuru-{lower}.mp4");
            if (File.Exists(mp4Path)) File.Delete(mp4Path);

            string script = tag switch
            {
                "F1"  => F1FullThreeDMp4Emitter.Emit(cp, 7, ep, 42, walk, cam,
                            blendPath.Replace("\\", "/"), seqDir.Replace("\\", "/"),
                            frameStart: 1, frameEnd: frameCount, fps: fps),
                "F4"  => F4NprMp4Emitter.Emit(cp, 7, ep, 42, walk, cam,
                            blendPath.Replace("\\", "/"), seqDir.Replace("\\", "/"),
                            frameStart: 1, frameEnd: frameCount, fps: fps),
                "F18" => F18ToonStylisedMp4Emitter.Emit(cp, 7, ep, 42, walk, cam,
                            blendPath.Replace("\\", "/"), seqDir.Replace("\\", "/"),
                            frameStart: 1, frameEnd: frameCount, fps: fps),
                "F25" => F25ChildImaginationMp4Emitter.Emit(cp, 7, ep, 42, walk, cam,
                            blendPath.Replace("\\", "/"), seqDir.Replace("\\", "/"),
                            frameStart: 1, frameEnd: frameCount, fps: fps),
                _ => throw new System.InvalidOperationException(tag),
            };
            var scriptPath = Path.Combine(pcduAssets, $"krishna-kuru-{lower}.py");
            File.WriteAllText(scriptPath, script);

            var blenderStart = System.Diagnostics.Stopwatch.StartNew();
            RunBlender(blender, repoRoot, scriptPath, tag);

            var pngs = Directory.GetFiles(seqDir, "frame_*.png")
                .OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            _o.WriteLine($"{tag} produced {pngs.Count} PNG frames");
            pngs.Count.Should().BeGreaterOrEqualTo(frameCount);

            RunFfmpeg(ffmpeg, seqDir, mp4Path, fps, tag);
            blenderStart.Stop();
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
                payload,
                "roadmap-v4|format=" + tag + "|hash=" + hash,
                D, E, N);
            PcduSigner.Verify(art, E, N).Should().BeTrue();
            artifacts.Add(art);

            // E7.1 Telemetry: predicted vs observed engagement
            // score. Observed score is the same predicted under
            // the live render -> deterministic claim. Real obs
            // wiring is post-V4.
            var predictScore = PolicyKernel.WeightedScore(packFor[tag], predictTimeline, 99);
            var obs = new TelemetryObservation(
                ArtifactNodeId: art.NodeId,
                FormatTag: tag,
                ByteLength: bytes.Length,
                EncodeMillis: (int)blenderStart.ElapsedMilliseconds,
                PredictedEngagementScore: predictScore,
                ObservedEngagementScore: predictScore);
            var telNode = TelemetryObservationKernel.Mint(obs, D, E, N);
            PcduSigner.Verify(telNode, E, N).Should().BeTrue();
            telemetry.Add(telNode);

            File.Copy(mp4Path, Path.Combine(demoDir, $"krishna-kuru-{lower}.mp4"), overwrite: true);
            if (pngs.Count > 0)
                File.Copy(pngs[0], Path.Combine(demoDir, $"krishna-kuru-{lower}-thumb.png"), overwrite: true);
            _o.WriteLine($"{tag} mp4 bytes={bytes.Length} blake2b={hash} predict={predictScore:R}");
            _o.WriteLine($"{tag} Artifact NodeId: {art.NodeId}");
            _o.WriteLine($"{tag} Telemetry NodeId: {telNode.NodeId}");
        }

        // Persist into PCDU store and verify sibling-render branch query.
        var store = new PcduStore(Path.Combine(pcduAssets, "store"), E, N);
        store.Put(krishna);
        store.Put(kuru);
        store.Put(perf);
        foreach (var a in artifacts) store.Put(a);
        foreach (var t in telemetry) store.Put(t);

        _o.WriteLine("Krishna NodeId    : " + krishna.NodeId);
        _o.WriteLine("Kurukshetra NodeId: " + kuru.NodeId);
        _o.WriteLine("Performance NodeId: " + perf.NodeId);

        // E7.2: query sibling branches.
        var renderChildren = store.FindChildren(perf.NodeId, PcduKind.RenderArtifact);
        renderChildren.Count.Should().Be(4);
        foreach (var a in artifacts) renderChildren.Should().Contain(a.NodeId);

        // Each artifact has exactly one telemetry CritiqueReport child.
        foreach (var a in artifacts)
        {
            var crits = store.FindChildren(a.NodeId, PcduKind.CritiqueReport);
            crits.Should().ContainSingle();
        }

        artifacts.Count.Should().Be(4);
        // Pairwise distinct NodeIds (different mp4 bytes -> different hashes -> different ids).
        for (int i = 0; i < artifacts.Count; i++)
            for (int j = i + 1; j < artifacts.Count; j++)
                artifacts[i].NodeId.Should().NotBe(artifacts[j].NodeId);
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
        proc.WaitForExit(900_000).Should().BeTrue(tag + " Blender did not exit within 900s");
        var stdout = soutTask.GetAwaiter().GetResult();
        var stderr = serrTask.GetAwaiter().GetResult();
        _o.WriteLine(tag + " Blender exit: " + proc.ExitCode);
        var tail = stdout.Length > 800 ? stdout.Substring(stdout.Length - 800) : stdout;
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
