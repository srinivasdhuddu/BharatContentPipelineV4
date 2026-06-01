// Bharat Cinema OS · N30 Wave N30.2 — D9-new cross-tenant
// scene-mix rejection (Live-proof).
//
// Mirrors N26's cross-tenant Live-proof at the frame rung; lifts
// the same proof to the scene rung. Renders ONE real T9 frame +
// ONE real T14 frame via Blender 5.1, signs each as a 1-frame
// RenderedShotReceipt under its native axis-cell + composer, then
// runs three rejection attacks against RenderedSceneSigner.Sign:
//
//   Attack 1: NoirUrbanAxisCell+T9composer over [t9, t14]
//             expects shot[1]-axis-cell-mismatch
//   Attack 2: SciFiCorridorAxisCell+T14composer over [t9, t14]
//             expects shot[0]-axis-cell-mismatch
//   Attack 3: NoirUrbanAxisCell+T14composer over [t9, t9]
//             expects composer-id-mismatch
//
// ZERO substrate edits — pure exercise of the existing
// RenderedSceneSigner.Sign throws (lines 96-104) against real
// Blender bytes from two distinct tenants.
//
// Reason-trace Ns: cinema.movie.live.scene.cross-tenant.reject

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Movie.V1.Live.Receipts;
using Xunit;

namespace IntegrationTests.Movie.Live;

[Trait("Phase", "N30-D9-Live-CrossTenant-SceneMix-Reject")]
public sealed class T9T14CrossTenantSceneMixRejectionLiveTests
{
    public const string Ns = "cinema.movie.live.scene.cross-tenant.reject";

    private const int FrameWidthPx     = 320;
    private const int FrameHeightPx    = 180;
    private const int Samples          = 1;
    private const int TotalFramesPerShot = 1;
    private const int BlenderTimeoutMs = 240_000;

    private const string T9ShotId  = "T9-shot-only";
    private const string T14ShotId = "T14-shot-only";

    [Fact(DisplayName = Ns + " | Mixing real T9 + T14 shots into one scene is rejected by axis + composer guards")]
    public void Cross_Tenant_Scene_Mix_Is_Rejected_Against_Real_Blender_Bytes()
    {
        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(Ns + "|BCP_BLENDER_EXE missing/invalid");

        var sceneRoot = PrepOutputDir("T9_T14_cross_tenant_reject");

        // ---- render one real T9 frame, sign as 1-frame shot ----
        var t9Composer = new T9DetectiveRainAlleySceneComposer();
        var t9Axis     = NoirUrbanAxisCell.Value;
        var t9Shot = RenderOneFrameAsShot(
            blender, t9Composer, t9Axis, sceneRoot, T9ShotId);

        // ---- render one real T14 frame, sign as 1-frame shot ----
        var t14Composer = new T14SciFiCorridorBreachSceneComposer();
        var t14Axis     = SciFiCorridorAxisCell.Value;
        var t14Shot = RenderOneFrameAsShot(
            blender, t14Composer, t14Axis, sceneRoot, T14ShotId);

        // ---- sanity: native receipts must verify under fixture ----
        RenderedShotSigner.VerifyWithFixture(t9Shot)
            .Should().BeTrue(Ns + "|t9-native-shot-must-verify");
        RenderedShotSigner.VerifyWithFixture(t14Shot)
            .Should().BeTrue(Ns + "|t14-native-shot-must-verify");

        // Native receipts must bind to distinct axis-cells (else attack
        // is degenerate).
        t9Shot.StoryAxisTag.Should().NotBe(t14Shot.StoryAxisTag,
            Ns + "|t9-and-t14-must-bind-distinct-story-axes");

        var sceneStartedAt   = RenderedSceneReceipt.FixedFixtureUtc;
        var sceneCompletedAt = RenderedSceneReceipt.FixedFixtureUtc.AddSeconds(6);

        var attackLog = new StringBuilder();

        // ---- Attack 1: T9 identity, [t9, t14] ----
        var attack1 = Assert.Throws<InvalidOperationException>(() =>
            RenderedSceneSigner.SignWithFixture(
                "T9-T14-mix-attempt-1",
                t9Axis, t9Composer,
                new List<RenderedShotReceipt> { t9Shot, t14Shot },
                sceneStartedAt, sceneCompletedAt));
        attack1.Message.Should().Contain("shot[1]-axis-cell-mismatch",
            Ns + "|attack1-must-flag-t14-axis-mismatch");
        attackLog.AppendLine("ATTACK 1 (T9 identity over [t9,t14]) REJECTED: " + attack1.Message);

        // ---- Attack 2: T14 identity, [t9, t14] ----
        var attack2 = Assert.Throws<InvalidOperationException>(() =>
            RenderedSceneSigner.SignWithFixture(
                "T9-T14-mix-attempt-2",
                t14Axis, t14Composer,
                new List<RenderedShotReceipt> { t9Shot, t14Shot },
                sceneStartedAt, sceneCompletedAt));
        attack2.Message.Should().Contain("shot[0]-axis-cell-mismatch",
            Ns + "|attack2-must-flag-t9-axis-mismatch");
        attackLog.AppendLine("ATTACK 2 (T14 identity over [t9,t14]) REJECTED: " + attack2.Message);

        // ---- Attack 3: T9 axis but T14 composer over [t9, t9] ----
        // Axis check passes (both shots are T9), composer check throws.
        var attack3 = Assert.Throws<InvalidOperationException>(() =>
            RenderedSceneSigner.SignWithFixture(
                "T9-T14-mix-attempt-3",
                t9Axis, t14Composer,
                new List<RenderedShotReceipt> { t9Shot, t9Shot },
                sceneStartedAt, sceneCompletedAt));
        attack3.Message.Should().Contain("composer-mismatch",
            Ns + "|attack3-must-flag-composer-mismatch");
        attackLog.AppendLine("ATTACK 3 (T9 axis + T14 composer over [t9,t9]) REJECTED: " + attack3.Message);

        File.WriteAllText(
            Path.Combine(sceneRoot, "forged_attempts.txt"),
            attackLog.ToString());

        // ---- Sanity: native single-shot scene under correct identity must verify ----
        // (proves the throws were specifically about cross-tenant mixing,
        // not a general blockage on 1-shot scenes)
        var t9OnlyScene = RenderedSceneSigner.SignWithFixture(
            "T9-only-control",
            t9Axis, t9Composer,
            new List<RenderedShotReceipt> { t9Shot },
            sceneStartedAt, sceneCompletedAt);
        RenderedSceneSigner.VerifyWithFixture(t9OnlyScene)
            .Should().BeTrue(Ns + "|control-single-tenant-scene-must-verify");
        File.WriteAllText(
            Path.Combine(sceneRoot, "receipt_t9_only_control_scene.json"),
            JsonSerializer.Serialize(t9OnlyScene,
                new JsonSerializerOptions { WriteIndented = true }));
    }

    // ---- helpers -----------------------------------------------------

    /// <summary>
    /// One real Blender invocation that renders exactly one frame of
    /// the given composer into <c>{sceneRoot}/{shotId}/frames/</c>,
    /// signs the PNG, persists the per-frame receipt JSON, and
    /// aggregates into a 1-frame RenderedShotReceipt.
    /// </summary>
    private RenderedShotReceipt RenderOneFrameAsShot(
        string blender, ISceneComposer composer, AxisCell axisCell,
        string sceneRoot, string shotId)
    {
        var shotDir   = Path.Combine(sceneRoot, shotId);
        var framesDir = Path.Combine(shotDir, "frames");
        Directory.CreateDirectory(framesDir);

        var bpyPath = Path.Combine(shotDir, $"scene_{shotId}.py");
        File.WriteAllText(bpyPath, composer.BuildBpyScript((CinematicMovieReceipt?)null!));

        var startedAt = RenderedShotReceipt.FixedFixtureUtc;
        var (_, stderr, exit) = RunBlender(blender, bpyPath, framesDir);
        var completedAt = RenderedShotReceipt.FixedFixtureUtc.AddSeconds(2);

        if (exit != 0)
            throw new InvalidOperationException(
                $"{Ns}|{shotId}|blender-nonzero-exit|code={exit}|stderr-tail={Tail(stderr, 800)}");

        var pngs = Directory.GetFiles(framesDir, "frame_*.png")
                            .OrderBy(p => p, StringComparer.Ordinal)
                            .ToArray();
        pngs.Should().HaveCount(TotalFramesPerShot,
            $"{Ns}|{shotId}|expected-{TotalFramesPerShot}-frames|got={pngs.Length}|stderr-tail={Tail(stderr, 400)}");

        var frameReceipts = new List<RenderedFrameReceipt>(pngs.Length);
        foreach (var pngPath in pngs)
        {
            var pngBytes = File.ReadAllBytes(pngPath);
            pngBytes.Length.Should().BeGreaterThan(8 * 1024,
                $"{Ns}|{shotId}|png-too-small|path={pngPath}|bytes={pngBytes.Length}");

            var relPath = Path.Combine("shots", shotId, "frames", Path.GetFileName(pngPath))
                              .Replace(Path.DirectorySeparatorChar, '/');
            var fr = RenderedFrameSigner.SignWithFixture(
                axisCell, composer, relPath, pngBytes,
                FrameWidthPx, FrameHeightPx, Samples,
                RenderedFrameReceipt.FixedFixtureUtc);

            RenderedFrameSigner.VerifyWithFixture(fr)
                .Should().BeTrue($"{Ns}|{shotId}|per-frame-receipt-must-verify|{relPath}");
            frameReceipts.Add(fr);

            File.WriteAllText(
                Path.Combine(shotDir, $"receipt_{Path.GetFileNameWithoutExtension(pngPath)}.json"),
                JsonSerializer.Serialize(fr, new JsonSerializerOptions { WriteIndented = true }));
        }

        var shotReceipt = RenderedShotSigner.SignWithFixture(
            shotId, axisCell, composer, frameReceipts, startedAt, completedAt);

        File.WriteAllText(
            Path.Combine(sceneRoot, $"receipt_{shotId}.json"),
            JsonSerializer.Serialize(shotReceipt,
                new JsonSerializerOptions { WriteIndented = true }));

        return shotReceipt;
    }

    private static string PrepOutputDir(string subdir)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");

        var outputDir = Path.Combine(dir.FullName, "outputs", subdir);
        if (Directory.Exists(outputDir)) Directory.Delete(outputDir, recursive: true);
        Directory.CreateDirectory(outputDir);
        return outputDir;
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
        psi.ArgumentList.Add(TotalFramesPerShot.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(FrameWidthPx.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(FrameHeightPx.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(Samples.ToString(CultureInfo.InvariantCulture));

        using var p = Process.Start(psi)
            ?? throw new InvalidOperationException(Ns + "|blender-process-start-null");

        // Charter dotnet-process-pipe-deadlock memory: drain BEFORE WaitForExit.
        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();

        if (!p.WaitForExit(BlenderTimeoutMs))
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            throw new InvalidOperationException(
                $"{Ns}|blender-timeout|after-ms={BlenderTimeoutMs}");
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
