// Bharat Cinema OS · N29 Wave N29.2 — D7-Live scene-receipt closure.
//
// Drives Blender 5.1 TWICE against the T9 noir composer with
// distinct total_frames per invocation (shot A = 2 frames,
// shot B = 3 frames), signs each invocation's output as a
// RenderedShotReceipt, and aggregates both into a single signed
// RenderedSceneReceipt. Closes the rule #8 deviation declared
// in N28.1 (no Live gate at that phase) — paid forward as the
// D7-Live routed item.
//
// Reason-trace Ns: cinema.movie.live.scene.t9.aggregate

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Movie.V1.Live.Receipts;
using Xunit;

namespace IntegrationTests.Movie.Live;

[Trait("Phase", "N29-D7-Live-Scene-T9-Noir")]
public sealed class T9TwoShotSceneReceiptLiveTests
{
    public const string SceneNs = "cinema.movie.live.scene.t9.aggregate";

    private const int FrameWidthPx     = 320;
    private const int FrameHeightPx    = 180;
    private const int Samples          = 1;
    private const int ShotAFrames      = 2;
    private const int ShotBFrames      = 3;
    private const int BlenderTimeoutMs = 240_000;

    private const string SceneId = "T9-scene-001";
    private const string ShotAId = "T9-shot-A";
    private const string ShotBId = "T9-shot-B";

    [Fact(DisplayName = SceneNs + " | T9 two-shot scene aggregates per-shot receipts into one verifying RenderedSceneReceipt")]
    public void T9_Two_Shot_Scene_Aggregates_And_Verifies()
    {
        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(SceneNs + "|BCP_BLENDER_EXE missing/invalid");

        var sceneStartedAt = RenderedFrameReceipt.FixedFixtureUtc;

        var composer = new T9DetectiveRainAlleySceneComposer();
        var axisCell = NoirUrbanAxisCell.Value;

        var (sceneRoot, _) = PrepOutputDir("T9_scene_receipt");

        // ---- shot A: total_frames = 2 ----
        var shotAReceipt = RenderOneShot(
            blender, composer, axisCell, sceneRoot,
            ShotAId, ShotAFrames);

        // ---- shot B: total_frames = 3 ----
        var shotBReceipt = RenderOneShot(
            blender, composer, axisCell, sceneRoot,
            ShotBId, ShotBFrames);

        // Both shots must produce materially distinct ContentHashHex.
        // Structurally guaranteed because FrameCount is in
        // RenderedShotSigner.CanonicalBytes — different counts give
        // different canonical bytes give different content hash.
        // Asserted at runtime anyway so a regression would be loud.
        shotAReceipt.ContentHashHex
            .Should().NotBe(shotBReceipt.ContentHashHex,
                SceneNs + "|two-shots-must-differ-or-reorder-test-degenerates");
        shotAReceipt.FrameCount.Should().Be(ShotAFrames);
        shotBReceipt.FrameCount.Should().Be(ShotBFrames);

        var sceneCompletedAt = RenderedFrameReceipt.FixedFixtureUtc.AddSeconds(6);

        // ---- aggregate into scene receipt ----
        var shots = new List<RenderedShotReceipt> { shotAReceipt, shotBReceipt };
        var sceneReceipt = RenderedSceneSigner.SignWithFixture(
            SceneId, axisCell, composer, shots,
            sceneStartedAt, sceneCompletedAt);

        var sceneReceiptPath = Path.Combine(sceneRoot, "receipt_scene.json");
        File.WriteAllText(sceneReceiptPath,
            JsonSerializer.Serialize(sceneReceipt,
                new JsonSerializerOptions { WriteIndented = true }));
        File.Exists(sceneReceiptPath).Should().BeTrue(
            SceneNs + "|scene-receipt-json-must-exist");

        sceneReceipt.SceneId.Should().Be(SceneId);
        sceneReceipt.ShotCount.Should().Be(2);
        sceneReceipt.StoryAxisTag.Should().Be("T9-detective-rain-alley");
        sceneReceipt.NativityAxisTag.Should().Be("N9-neutral-urban-english");
        sceneReceipt.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        sceneReceipt.ComposerId.Should().Be("t9-detective-rain-alley");

        RenderedSceneSigner.VerifyWithFixture(sceneReceipt)
            .Should().BeTrue(SceneNs + "|scene-receipt-must-verify-under-fixture");
        RenderedSceneSigner.VerifyShots(sceneReceipt, shots)
            .Should().BeTrue(SceneNs + "|full-shot-chain-must-match");

        // ---- attacks ----
        var reordered = new List<RenderedShotReceipt> { shotBReceipt, shotAReceipt };
        RenderedSceneSigner.VerifyShots(sceneReceipt, reordered)
            .Should().BeFalse(SceneNs + "|reorder-attack-must-reject");

        var dropped = new List<RenderedShotReceipt> { shotAReceipt };
        RenderedSceneSigner.VerifyShots(sceneReceipt, dropped)
            .Should().BeFalse(SceneNs + "|drop-attack-must-reject");
    }

    // ---- helpers -------------------------------------------------

    /// <summary>
    /// One real Blender invocation that renders <paramref name="totalFrames"/>
    /// frames of T9 noir into <c>{sceneRoot}/{shotId}/frames/</c>,
    /// signs each PNG, aggregates them into a RenderedShotReceipt,
    /// and persists the per-frame + shot receipt JSON files.
    /// </summary>
    private RenderedShotReceipt RenderOneShot(
        string blender, T9DetectiveRainAlleySceneComposer composer,
        AxisCell axisCell, string sceneRoot, string shotId, int totalFrames)
    {
        var shotDir   = Path.Combine(sceneRoot, shotId);
        var framesDir = Path.Combine(shotDir, "frames");
        Directory.CreateDirectory(framesDir);

        var bpyPath = Path.Combine(shotDir, $"scene_{shotId}.py");
        File.WriteAllText(bpyPath, composer.BuildBpyScript((CinematicMovieReceipt?)null!));

        var startedAt = RenderedShotReceipt.FixedFixtureUtc;
        var (_, stderr, exit) = RunBlender(blender, bpyPath, framesDir, totalFrames);
        var completedAt = RenderedShotReceipt.FixedFixtureUtc.AddSeconds(2);

        if (exit != 0)
            throw new InvalidOperationException(
                $"{SceneNs}|{shotId}|blender-nonzero-exit|code={exit}|stderr-tail={Tail(stderr, 800)}");

        var pngs = Directory.GetFiles(framesDir, "frame_*.png")
                            .OrderBy(p => p, StringComparer.Ordinal)
                            .ToArray();
        pngs.Should().HaveCount(totalFrames,
            $"{SceneNs}|{shotId}|expected-{totalFrames}-frames|got={pngs.Length}|stderr-tail={Tail(stderr, 400)}");

        var frameReceipts = new List<RenderedFrameReceipt>(pngs.Length);
        foreach (var pngPath in pngs)
        {
            var pngBytes = File.ReadAllBytes(pngPath);
            pngBytes.Length.Should().BeGreaterThan(8 * 1024,
                $"{SceneNs}|{shotId}|png-too-small|path={pngPath}|bytes={pngBytes.Length}");

            var relPath = Path.Combine("shots", shotId, "frames", Path.GetFileName(pngPath))
                              .Replace(Path.DirectorySeparatorChar, '/');
            var fr = RenderedFrameSigner.SignWithFixture(
                axisCell, composer, relPath, pngBytes,
                FrameWidthPx, FrameHeightPx, Samples,
                RenderedFrameReceipt.FixedFixtureUtc);

            RenderedFrameSigner.VerifyWithFixture(fr)
                .Should().BeTrue($"{SceneNs}|{shotId}|per-frame-receipt-must-verify|{relPath}");
            frameReceipts.Add(fr);

            File.WriteAllText(
                Path.Combine(shotDir, $"receipt_{Path.GetFileNameWithoutExtension(pngPath)}.json"),
                JsonSerializer.Serialize(fr, new JsonSerializerOptions { WriteIndented = true }));
        }

        var shotReceipt = RenderedShotSigner.SignWithFixture(
            shotId, axisCell, composer, frameReceipts, startedAt, completedAt);

        RenderedShotSigner.VerifyWithFixture(shotReceipt)
            .Should().BeTrue($"{SceneNs}|{shotId}|shot-receipt-must-verify");

        File.WriteAllText(
            Path.Combine(sceneRoot, $"receipt_{shotId}.json"),
            JsonSerializer.Serialize(shotReceipt,
                new JsonSerializerOptions { WriteIndented = true }));

        return shotReceipt;
    }

    private static (string outputDir, string framesDir) PrepOutputDir(string subdir)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException("repo-root-not-found");

        var outputDir = Path.Combine(dir.FullName, "outputs", subdir);
        if (Directory.Exists(outputDir)) Directory.Delete(outputDir, recursive: true);
        Directory.CreateDirectory(outputDir);
        return (outputDir, outputDir);
    }

    private static (string stdout, string stderr, int exitCode) RunBlender(
        string blender, string bpyPath, string framesDir, int totalFrames)
    {
        var psi = new ProcessStartInfo
        {
            FileName               = blender,
            UseShellExecute        = false,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            CreateNoWindow         = true,
            WorkingDirectory       = Path.GetDirectoryName(bpyPath)!,
        };
        psi.ArgumentList.Add("-b");
        psi.ArgumentList.Add("--python");
        psi.ArgumentList.Add(bpyPath);
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add(framesDir);
        psi.ArgumentList.Add(totalFrames.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(FrameWidthPx.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(FrameHeightPx.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(Samples.ToString(CultureInfo.InvariantCulture));

        using var p = Process.Start(psi)
            ?? throw new InvalidOperationException("blender-process-start-null");

        // Charter dotnet-process-pipe-deadlock memory: drain BEFORE WaitForExit.
        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();

        if (!p.WaitForExit(BlenderTimeoutMs))
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            throw new InvalidOperationException(
                $"blender-timeout|after-ms={BlenderTimeoutMs}");
        }

        return (stdoutTask.GetAwaiter().GetResult(),
                stderrTask.GetAwaiter().GetResult(),
                p.ExitCode);
    }

    private static string Tail(string? text, int maxChars)
    {
        if (string.IsNullOrEmpty(text)) return "<empty>";
        return text.Length <= maxChars ? text : text.Substring(text.Length - maxChars);
    }
}
