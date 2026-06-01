// Bharat Cinema OS · N24 Wave N24.2 — D1 first pixel-output gate.
//
// NAMESPACE contains `.Live.` → excluded from the vow-11 charter by
// the standard "FullyQualifiedName!~Live" filter. Silently skipped
// when RUN_REAL_RENDER is not set to "1".
//
// One falsifiable question:
//
//   Does `new T14SciFiCorridorBreachSceneComposer().BuildBpyScript(null!)`
//   emit a string that, when executed by a real Blender 5.1
//   `--background --python`, produces a non-trivial PNG on disk?
//
// Assertions (when the gate is on AND BCP_BLENDER_EXE points to a
// real Blender):
//   (a) exactly one frame_*.png exists in frames_dir
//   (b) > 8 KiB (rules out 0-byte sentinels and tiny header-only files)
//   (c) PNG magic bytes 89 50 4E 47 0D 0A 1A 0A
//   (d) byte variance > 0 (not a uniform fill — proves the scene composed)
//
// Honest scope: this is NOT a fidelity test. It does not assert
// the corridor "looks right". It asserts the substrate produces
// real pixels for the brand-new third-domain T14 tenant — the
// smallest fact that turns the N23 type-level proof into a real
// rendered artifact.
//
// Reason-trace Ns: cinema.movie.live.composer.t14.pixel-gate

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

[Trait("Phase", "N24-D1-FirstPixelGate")]
public sealed class T14SciFiCorridorBreachRenderLiveTests
{
    public const string Ns = "cinema.movie.live.composer.t14.pixel-gate";

    private const int FrameWidthPx  = 320;
    private const int FrameHeightPx = 180;
    private const int Samples       = 1;
    private const int TotalFrames   = 1;
    private const int BlenderTimeoutMs = 240_000;

    [Fact(DisplayName = Ns + " | T14 composer emits bpy that renders a real PNG via Blender 5.1")]
    public void T14_Composer_Renders_Real_Png_When_Blender_Available()
    {
        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // operator did not opt-in; silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(Ns + "|BCP_BLENDER_EXE missing/invalid");

        // ---- locate repo root + prep output dir ----
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null)
            throw new InvalidOperationException(Ns + "|repo-root-not-found");

        var outputDir = Path.Combine(dir.FullName, "outputs", "T14_render_smoke");
        if (Directory.Exists(outputDir))
            Directory.Delete(outputDir, recursive: true);
        Directory.CreateDirectory(outputDir);

        var framesDir = Path.Combine(outputDir, "frames");
        Directory.CreateDirectory(framesDir);

        // ---- emit the T14 composer bpy script ----
        var composer = new T14SciFiCorridorBreachSceneComposer();
        composer.ComposerId.Should().Be("t14-scifi-corridor-breach",
            $"{Ns}|composer-id-must-be-stable");

        var bpyScript = composer.BuildBpyScript((CinematicMovieReceipt?)null!);
        bpyScript.Should().NotBeNullOrWhiteSpace($"{Ns}|composer-script-must-be-non-empty");

        var bpyPath = Path.Combine(outputDir, "scene_t14.py");
        File.WriteAllText(bpyPath, bpyScript);

        // ---- spawn Blender --background --python ----
        var psi = new ProcessStartInfo
        {
            FileName               = blender,
            UseShellExecute        = false,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            CreateNoWindow         = true,
            WorkingDirectory       = outputDir,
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
            ?? throw new InvalidOperationException($"{Ns}|blender-process-start-null");

        // Charter (dotnet-process-pipe-deadlock memory): drain stdout
        // AND stderr BEFORE WaitForExit to avoid the ~4 KiB pipe-fill
        // deadlock on Windows when Blender prints its long banner.
        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();

        if (!p.WaitForExit(BlenderTimeoutMs))
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            throw new InvalidOperationException(
                $"{Ns}|blender-timeout|after-ms={BlenderTimeoutMs}");
        }

        var stdout = stdoutTask.GetAwaiter().GetResult();
        var stderr = stderrTask.GetAwaiter().GetResult();

        if (p.ExitCode != 0)
            throw new InvalidOperationException(
                $"{Ns}|blender-nonzero-exit|code={p.ExitCode}|stderr-tail={Tail(stderr, 800)}|stdout-tail={Tail(stdout, 800)}");

        // ---- (a) exactly one frame_*.png ----
        var frames = Directory.GetFiles(framesDir, "frame_*.png");
        frames.Should().HaveCount(TotalFrames,
            $"{Ns}|expected-{TotalFrames}-frames|got={frames.Length}|stderr-tail={Tail(stderr, 400)}");

        var pngPath = frames[0];
        var pngBytes = File.ReadAllBytes(pngPath);

        // ---- (b) > 8 KiB ----
        pngBytes.Length.Should().BeGreaterThan(8 * 1024,
            $"{Ns}|png-too-small|path={pngPath}|bytes={pngBytes.Length}");

        // ---- (c) PNG magic ----
        byte[] magic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        pngBytes.Take(magic.Length).ToArray()
            .Should().Equal(magic, $"{Ns}|png-magic-mismatch|path={pngPath}");

        // ---- (d) non-trivial byte variance ----
        // Sample the file body (skip the 8-byte magic + ~25-byte IHDR)
        // and require that at least 16 distinct byte values appear.
        // A uniform fill (all-black / all-white / corrupt sentinel)
        // would fail this — the scene must have actually composed.
        var body = pngBytes.Skip(40).Take(Math.Min(pngBytes.Length - 40, 65536));
        var distinct = body.Distinct().Count();
        distinct.Should().BeGreaterThan(16,
            $"{Ns}|png-low-variance|distinct-bytes={distinct}|path={pngPath}");
    }

    private static string Tail(string? text, int maxChars)
    {
        if (string.IsNullOrEmpty(text)) return "<empty>";
        return text.Length <= maxChars ? text : text.Substring(text.Length - maxChars);
    }

    // ------------------------------------------------------------------
    // N25 Wave N25.3 — D2 axis-cell receipt chain on the rendered PNG.
    //   (g) receipt verifies under the charter RSA fixture
    //   (h) receipt.StoryAxisTag == "T14-scifi-corridor-breach"
    //   (i) receipt.FrameHashBlake2bHex matches Blake2b(framePngBytes)
    //   (j) flipping one byte of the PNG fails VerifyFrameBytes
    //
    // This fact does its own render to keep xUnit fact-isolation;
    // ~8s second Blender spawn is acceptable for an opt-in live gate.
    // Reason-trace Ns: cinema.movie.live.composer.t14.receipt-chain
    // ------------------------------------------------------------------
    [Fact(DisplayName = "cinema.movie.live.composer.t14.receipt-chain | T14 real render produces signed axis-cell-bound receipt")]
    public void T14_Real_Render_Produces_Signed_AxisCell_Bound_Receipt()
    {
        const string ChainNs = "cinema.movie.live.composer.t14.receipt-chain";

        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(ChainNs + "|BCP_BLENDER_EXE missing/invalid");

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(ChainNs + "|repo-root-not-found");

        var outputDir = Path.Combine(dir.FullName, "outputs", "T14_render_receipt");
        if (Directory.Exists(outputDir)) Directory.Delete(outputDir, recursive: true);
        Directory.CreateDirectory(outputDir);
        var framesDir = Path.Combine(outputDir, "frames");
        Directory.CreateDirectory(framesDir);

        var composer = new T14SciFiCorridorBreachSceneComposer();
        var bpyScript = composer.BuildBpyScript((CinematicMovieReceipt?)null!);
        var bpyPath = Path.Combine(outputDir, "scene_t14.py");
        File.WriteAllText(bpyPath, bpyScript);

        var psi = new ProcessStartInfo
        {
            FileName               = blender,
            UseShellExecute        = false,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            CreateNoWindow         = true,
            WorkingDirectory       = outputDir,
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
            ?? throw new InvalidOperationException(ChainNs + "|blender-process-start-null");
        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(BlenderTimeoutMs))
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            throw new InvalidOperationException(ChainNs + "|blender-timeout");
        }
        var stderr = stderrTask.GetAwaiter().GetResult();
        _ = stdoutTask.GetAwaiter().GetResult();
        if (p.ExitCode != 0)
            throw new InvalidOperationException(
                $"{ChainNs}|blender-nonzero-exit|code={p.ExitCode}|stderr-tail={Tail(stderr, 800)}");

        var frames = Directory.GetFiles(framesDir, "frame_*.png");
        frames.Should().HaveCount(TotalFrames, ChainNs + "|expected-1-frame");
        var pngPath = frames[0];
        var pngBytes = File.ReadAllBytes(pngPath);
        pngBytes.Length.Should().BeGreaterThan(8 * 1024, ChainNs + "|png-too-small");

        // ---- D2: sign + verify the receipt over the real bytes ----
        var axisCell = SciFiCorridorAxisCell.Value;
        var frameRelPath = Path.Combine("frames", Path.GetFileName(pngPath))
                              .Replace(Path.DirectorySeparatorChar, '/');
        var receipt = RenderedFrameSigner.SignWithFixture(
            axisCell, composer, frameRelPath, pngBytes,
            FrameWidthPx, FrameHeightPx, Samples,
            RenderedFrameReceipt.FixedFixtureUtc);

        // Persist receipt JSON for brother's audit.
        var receiptPath = Path.Combine(outputDir, "receipt_t14.json");
        File.WriteAllText(receiptPath,
            JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true }));
        File.Exists(receiptPath).Should().BeTrue(ChainNs + "|receipt-json-must-exist");

        // ---- (g) receipt verifies under fixture ----
        RenderedFrameSigner.VerifyWithFixture(receipt)
            .Should().BeTrue(ChainNs + "|receipt-must-verify-under-fixture");

        // ---- (h) receipt's StoryAxisTag is T14 axis-cell ----
        receipt.StoryAxisTag.Should().Be("T14-scifi-corridor-breach",
            ChainNs + "|story-axis-must-bind-t14");
        receipt.NativityAxisTag.Should().Be("N14-neutral-corridor-english",
            ChainNs + "|nativity-axis-must-bind-N14");
        receipt.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema",
            ChainNs + "|format-axis-must-bind-F1");
        receipt.ComposerId.Should().Be("t14-scifi-corridor-breach",
            ChainNs + "|composer-id-must-bind-t14");

        // ---- (i) frame-hash field matches real PNG bytes ----
        RenderedFrameSigner.VerifyFrameBytes(receipt, pngBytes)
            .Should().BeTrue(ChainNs + "|frame-hash-must-match-real-png");
        receipt.FrameBytes.Should().Be(pngBytes.LongLength,
            ChainNs + "|frame-bytes-count-must-match");

        // ---- (j) flipping one byte of the PNG fails VerifyFrameBytes ----
        var tampered = (byte[])pngBytes.Clone();
        tampered[tampered.Length / 2] ^= 0xFF;
        RenderedFrameSigner.VerifyFrameBytes(receipt, tampered)
            .Should().BeFalse(ChainNs + "|byte-tamper-must-reject");
    }
}
