// Bharat Cinema OS · N26 Wave N26.2 — D1+D2 ladder-out to T9 noir.
//
// NAMESPACE contains `.Live.` → excluded from the vow-11 charter by
// the standard "FullyQualifiedName!~Live" filter. Silently skipped
// when RUN_REAL_RENDER is not set to "1".
//
// Mirrors `T14SciFiCorridorBreachRenderLiveTests` structurally:
//
//   Fact 1 (pixel-gate):     T9 composer emits bpy that renders
//                            a real PNG via Blender 5.1.
//   Fact 2 (receipt-chain):  Real T9 render produces a signed,
//                            noir-axis-cell-bound receipt that
//                            verifies under the charter fixture
//                            and rejects byte-tamper.
//
// Reason-trace Ns: cinema.movie.live.composer.t9.pixel-gate
//                  cinema.movie.live.composer.t9.receipt-chain

using System;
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

[Trait("Phase", "N26-D2-LadderOut-T9-Noir")]
public sealed class T9DetectiveRainAlleyRenderLiveTests
{
    public const string PixelNs = "cinema.movie.live.composer.t9.pixel-gate";
    public const string ChainNs = "cinema.movie.live.composer.t9.receipt-chain";

    private const int FrameWidthPx     = 320;
    private const int FrameHeightPx    = 180;
    private const int Samples          = 1;
    private const int TotalFrames      = 1;
    private const int BlenderTimeoutMs = 240_000;

    [Fact(DisplayName = PixelNs + " | T9 composer emits bpy that renders a real PNG via Blender 5.1")]
    public void T9_Composer_Renders_Real_Png_When_Blender_Available()
    {
        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(PixelNs + "|BCP_BLENDER_EXE missing/invalid");

        var (outputDir, framesDir) = PrepOutputDir("T9_render_smoke");
        var composer = new T9DetectiveRainAlleySceneComposer();
        composer.ComposerId.Should().Be("t9-detective-rain-alley",
            $"{PixelNs}|composer-id-must-be-stable");

        var bpyPath = Path.Combine(outputDir, "scene_t9.py");
        File.WriteAllText(bpyPath, composer.BuildBpyScript((CinematicMovieReceipt?)null!));

        var (stdout, stderr, exit) = RunBlender(blender, bpyPath, framesDir);
        if (exit != 0)
            throw new InvalidOperationException(
                $"{PixelNs}|blender-nonzero-exit|code={exit}|stderr-tail={Tail(stderr, 800)}|stdout-tail={Tail(stdout, 800)}");

        var frames = Directory.GetFiles(framesDir, "frame_*.png");
        frames.Should().HaveCount(TotalFrames,
            $"{PixelNs}|expected-{TotalFrames}-frames|got={frames.Length}|stderr-tail={Tail(stderr, 400)}");

        var pngPath = frames[0];
        var pngBytes = File.ReadAllBytes(pngPath);

        pngBytes.Length.Should().BeGreaterThan(8 * 1024,
            $"{PixelNs}|png-too-small|path={pngPath}|bytes={pngBytes.Length}");

        byte[] magic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        pngBytes.Take(magic.Length).ToArray()
            .Should().Equal(magic, $"{PixelNs}|png-magic-mismatch|path={pngPath}");

        var body = pngBytes.Skip(40).Take(Math.Min(pngBytes.Length - 40, 65536));
        var distinct = body.Distinct().Count();
        distinct.Should().BeGreaterThan(16,
            $"{PixelNs}|png-low-variance|distinct-bytes={distinct}|path={pngPath}");
    }

    [Fact(DisplayName = ChainNs + " | T9 real render produces signed noir-axis-cell-bound receipt")]
    public void T9_Real_Render_Produces_Signed_AxisCell_Bound_Receipt()
    {
        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(ChainNs + "|BCP_BLENDER_EXE missing/invalid");

        var (outputDir, framesDir) = PrepOutputDir("T9_render_receipt");
        var composer = new T9DetectiveRainAlleySceneComposer();
        var bpyPath = Path.Combine(outputDir, "scene_t9.py");
        File.WriteAllText(bpyPath, composer.BuildBpyScript((CinematicMovieReceipt?)null!));

        var (_, stderr, exit) = RunBlender(blender, bpyPath, framesDir);
        if (exit != 0)
            throw new InvalidOperationException(
                $"{ChainNs}|blender-nonzero-exit|code={exit}|stderr-tail={Tail(stderr, 800)}");

        var frames = Directory.GetFiles(framesDir, "frame_*.png");
        frames.Should().HaveCount(TotalFrames, ChainNs + "|expected-1-frame");
        var pngPath = frames[0];
        var pngBytes = File.ReadAllBytes(pngPath);
        pngBytes.Length.Should().BeGreaterThan(8 * 1024, ChainNs + "|png-too-small");

        // ---- D2 receipt-chain (noir axis-cell) ----
        var axisCell = NoirUrbanAxisCell.Value;
        var frameRelPath = Path.Combine("frames", Path.GetFileName(pngPath))
                              .Replace(Path.DirectorySeparatorChar, '/');
        var receipt = RenderedFrameSigner.SignWithFixture(
            axisCell, composer, frameRelPath, pngBytes,
            FrameWidthPx, FrameHeightPx, Samples,
            RenderedFrameReceipt.FixedFixtureUtc);

        var receiptPath = Path.Combine(outputDir, "receipt_t9.json");
        File.WriteAllText(receiptPath,
            JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true }));
        File.Exists(receiptPath).Should().BeTrue(ChainNs + "|receipt-json-must-exist");

        RenderedFrameSigner.VerifyWithFixture(receipt)
            .Should().BeTrue(ChainNs + "|receipt-must-verify-under-fixture");

        receipt.StoryAxisTag.Should().Be("T9-detective-rain-alley",
            ChainNs + "|story-axis-must-bind-t9");
        receipt.NativityAxisTag.Should().Be("N9-neutral-urban-english",
            ChainNs + "|nativity-axis-must-bind-N9");
        receipt.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema",
            ChainNs + "|format-axis-must-bind-F1");
        receipt.ComposerId.Should().Be("t9-detective-rain-alley",
            ChainNs + "|composer-id-must-bind-t9");

        RenderedFrameSigner.VerifyFrameBytes(receipt, pngBytes)
            .Should().BeTrue(ChainNs + "|frame-hash-must-match-real-png");
        receipt.FrameBytes.Should().Be(pngBytes.LongLength,
            ChainNs + "|frame-bytes-count-must-match");

        var tampered = (byte[])pngBytes.Clone();
        tampered[tampered.Length / 2] ^= 0xFF;
        RenderedFrameSigner.VerifyFrameBytes(receipt, tampered)
            .Should().BeFalse(ChainNs + "|byte-tamper-must-reject");
    }

    // ----- helpers -------------------------------------------------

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

        // Charter: drain stdout AND stderr BEFORE WaitForExit
        // (dotnet-process-pipe-deadlock memory).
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
