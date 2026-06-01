// Bharat Cinema OS · N27 Wave N27.3 — D5-future Live gate.
//
// Renders T9 noir at total_frames=2 via real Blender 5.1, signs
// each PNG with RenderedFrameSigner, aggregates into a single
// RenderedShotReceipt, and asserts:
//
//   - Both per-frame receipts verify under the charter fixture.
//   - The shot receipt verifies under the fixture.
//   - VerifyFrames (full chain re-aggregation) returns true.
//   - Reorder attack (swap frames[0] <-> frames[1]) rejected.
//   - Drop attack (present only frames[0]) rejected.
//
// Reason-trace Ns: cinema.movie.live.shot.t9.aggregate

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

[Trait("Phase", "N27-D5-ShotReceipt-T9-Noir")]
public sealed class T9MultiFrameShotReceiptLiveTests
{
    public const string ShotNs = "cinema.movie.live.shot.t9.aggregate";

    private const int FrameWidthPx     = 320;
    private const int FrameHeightPx    = 180;
    private const int Samples          = 1;
    private const int TotalFrames      = 2;
    private const int BlenderTimeoutMs = 240_000;

    private const string ShotId = "T9-shot-001";

    [Fact(DisplayName = ShotNs + " | T9 two-frame shot aggregates per-frame receipts into one verifying RenderedShotReceipt")]
    public void T9_Two_Frame_Shot_Aggregates_And_Verifies()
    {
        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(ShotNs + "|BCP_BLENDER_EXE missing/invalid");

        var (outputDir, framesDir) = PrepOutputDir("T9_shot_receipt");
        var composer = new T9DetectiveRainAlleySceneComposer();
        var bpyPath = Path.Combine(outputDir, "scene_t9_shot.py");
        File.WriteAllText(bpyPath, composer.BuildBpyScript((CinematicMovieReceipt?)null!));

        var startedAt = RenderedFrameReceipt.FixedFixtureUtc;
        var (_, stderr, exit) = RunBlender(blender, bpyPath, framesDir);
        var completedAt = RenderedFrameReceipt.FixedFixtureUtc.AddSeconds(2);

        if (exit != 0)
            throw new InvalidOperationException(
                $"{ShotNs}|blender-nonzero-exit|code={exit}|stderr-tail={Tail(stderr, 800)}");

        var pngs = Directory.GetFiles(framesDir, "frame_*.png")
                            .OrderBy(p => p, StringComparer.Ordinal)
                            .ToArray();
        pngs.Should().HaveCount(TotalFrames,
            $"{ShotNs}|expected-{TotalFrames}-frames|got={pngs.Length}|stderr-tail={Tail(stderr, 400)}");

        // ---- sign each frame ----
        var axisCell = NoirUrbanAxisCell.Value;
        var frameReceipts = new List<RenderedFrameReceipt>(pngs.Length);
        foreach (var pngPath in pngs)
        {
            var pngBytes = File.ReadAllBytes(pngPath);
            pngBytes.Length.Should().BeGreaterThan(8 * 1024,
                $"{ShotNs}|png-too-small|path={pngPath}|bytes={pngBytes.Length}");

            var relPath = Path.Combine("frames", Path.GetFileName(pngPath))
                              .Replace(Path.DirectorySeparatorChar, '/');
            var fr = RenderedFrameSigner.SignWithFixture(
                axisCell, composer, relPath, pngBytes,
                FrameWidthPx, FrameHeightPx, Samples,
                RenderedFrameReceipt.FixedFixtureUtc);

            RenderedFrameSigner.VerifyWithFixture(fr)
                .Should().BeTrue($"{ShotNs}|per-frame-receipt-must-verify|{relPath}");
            frameReceipts.Add(fr);

            File.WriteAllText(
                Path.Combine(outputDir, $"receipt_{Path.GetFileNameWithoutExtension(pngPath)}.json"),
                JsonSerializer.Serialize(fr, new JsonSerializerOptions { WriteIndented = true }));
        }

        // Sanity: the two frames must actually differ (camera keyframes
        // at frame=1 and frame=total_frames make this so) — if they
        // were identical the chain test would be trivially symmetric.
        frameReceipts[0].FrameHashBlake2bHex
            .Should().NotBe(frameReceipts[1].FrameHashBlake2bHex,
                ShotNs + "|two-frames-must-differ-or-reorder-test-degenerates");

        // ---- aggregate into shot receipt ----
        var shotReceipt = RenderedShotSigner.SignWithFixture(
            ShotId, axisCell, composer, frameReceipts, startedAt, completedAt);

        var shotReceiptPath = Path.Combine(outputDir, "receipt_shot.json");
        File.WriteAllText(shotReceiptPath,
            JsonSerializer.Serialize(shotReceipt, new JsonSerializerOptions { WriteIndented = true }));
        File.Exists(shotReceiptPath).Should().BeTrue(ShotNs + "|shot-receipt-json-must-exist");

        shotReceipt.ShotId.Should().Be(ShotId);
        shotReceipt.FrameCount.Should().Be(TotalFrames);
        shotReceipt.StoryAxisTag.Should().Be("T9-detective-rain-alley");
        shotReceipt.NativityAxisTag.Should().Be("N9-neutral-urban-english");
        shotReceipt.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        shotReceipt.ComposerId.Should().Be("t9-detective-rain-alley");

        RenderedShotSigner.VerifyWithFixture(shotReceipt)
            .Should().BeTrue(ShotNs + "|shot-receipt-must-verify-under-fixture");
        RenderedShotSigner.VerifyFrames(shotReceipt, frameReceipts)
            .Should().BeTrue(ShotNs + "|full-frame-chain-must-match");

        // ---- attacks ----
        var reordered = new List<RenderedFrameReceipt>
        {
            frameReceipts[1], frameReceipts[0]
        };
        RenderedShotSigner.VerifyFrames(shotReceipt, reordered)
            .Should().BeFalse(ShotNs + "|reorder-attack-must-reject");

        var dropped = new List<RenderedFrameReceipt> { frameReceipts[0] };
        RenderedShotSigner.VerifyFrames(shotReceipt, dropped)
            .Should().BeFalse(ShotNs + "|drop-attack-must-reject");
    }

    // ----- helpers (same shape as N26 T9 IT) -----------------------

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
        var framesDir = Path.Combine(outputDir, "frames");
        Directory.CreateDirectory(framesDir);
        return (outputDir, framesDir);
    }

    private static (string stdout, string stderr, int exitCode) RunBlender(
        string blender, string bpyPath, string framesDir)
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
        psi.ArgumentList.Add(TotalFrames.ToString(CultureInfo.InvariantCulture));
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
