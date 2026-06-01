// Bharat Cinema OS - Phase M7b - CinematicLiveMovieRunner end-to-end.
//
// NAMESPACE contains `.Live.` -> excluded from the vow-11 charter
// by the standard "FullyQualifiedName!~Live" filter. Silently
// skipped when RUN_REAL_RENDER is not set to "1".
//
// Runs the FULL live pipeline:
//   * builds a signed M7a CinematicMovieReceipt over 5 beats
//   * synthesises real M5 BGM bytes + 5 M6 voice verse bytes
//   * spawns Blender 5.1 to render 150 frames @ 1920x1080 (5 fps x 30 s)
//   * spawns ffmpeg twice (audio mix, then video mux)
//   * asserts final.mp4 exists, > 100 KB, signed receipt verifies

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.PilotStory.V1;
using SharedLibrary.Intelligence.Voice.V1;
using Xunit;

namespace IntegrationTests.Movie.Live;

[Trait("Phase", "M7b-CinematicLiveMovie")]
public sealed class CinematicLiveMovieRunnerLiveTests
{
    public const string Ns = "cinema.movie.t7.live";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string LockedStory     = CinematicMovieReceipt.LockedStoryAxisTag;
    private const string LockedNativity  = CinematicMovieReceipt.LockedNativityAxisTag;
    private const string KrishnaVerse    = "krishna arjuna samvaadam";

    private static readonly string[] BeatIds = new[]
    {
        "beat_m7b_one",
        "beat_m7b_two",
        "beat_m7b_three",
        "beat_m7b_four",
        "beat_m7b_five",
    };

    [Fact(DisplayName = Ns + " | live T7 movie end-to-end on Blender-equipped box")]
    public void Live_T7_Movie_E2E()
    {
        var flag = Environment.GetEnvironmentVariable(CinematicLiveMovieRunner.GateEnvVar);
        if (!string.Equals(flag, "1", StringComparison.Ordinal))
            return; // operator did not opt-in; silent skip

        var blender = Environment.GetEnvironmentVariable("BCP_BLENDER_EXE");
        var ffmpeg  = Environment.GetEnvironmentVariable("BCP_FFMPEG_EXE");
        if (string.IsNullOrWhiteSpace(blender) || !File.Exists(blender))
            throw new InvalidOperationException(Ns + "|BCP_BLENDER_EXE missing/invalid");
        if (string.IsNullOrWhiteSpace(ffmpeg) || !File.Exists(ffmpeg))
            throw new InvalidOperationException(Ns + "|BCP_FFMPEG_EXE missing/invalid");

        // Locate repo root.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");

        var outputDir = Path.Combine(dir.FullName, "outputs", "T7_N1_F1");
        if (Directory.Exists(outputDir))
            Directory.Delete(outputDir, recursive: true);
        Directory.CreateDirectory(outputDir);

        // ---- Build signed M7a CinematicMovieReceipt for 5 beats ----
        const int    fps             = 1;
        const int    framesPerBeat   = 6;
        const double requiredSeconds = 30.0;
        const double voiceSeconds    = 5.0;

        var demoBeats = new List<ThirtySecondDemoComposer.Beat>(BeatIds.Length);
        foreach (var id in BeatIds)
            demoBeats.Add(BuildDemoBeat(id, framesPerBeat));
        var demo = ThirtySecondDemoComposer.Compose(demoBeats, D, E, N, fps, requiredSeconds);

        var esp = EspBgmSigner.Sign(EspBgmSigner.Assemble(
            SignedTensor("beat_bgm"), LockedStory, LockedNativity), D, E, N);
        var motifLib = MotifLibrarySigner.Sign(MotifLibrarySigner.Assemble(
            libraryId: "lib-m7b",
            entries: new[] { new MotifEntry(LockedStory, LockedNativity, 220.0,
                                            new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);
        var (bgmDraft, bgmWavBytes) = EspMixedBgmRenderer.Mix(esp, motifLib, requiredSeconds);
        var bgmReceipt = EspMixedBgmRenderer.Sign(bgmDraft, D, E, N);

        var voiceBeats = new List<CinematicMovieBeat>(BeatIds.Length);
        var voiceBytes = new List<byte[]>(BeatIds.Length);
        foreach (var id in BeatIds)
        {
            var (vDraft, vBytes) = EspVoiceVerseRenderer.Mix(
                id, LockedStory, LockedNativity,
                T7VoiceEmbodimentTokens.Hero, KrishnaVerse, voiceSeconds);
            voiceBeats.Add(new CinematicMovieBeat(id,
                EspVoiceVerseRenderer.Sign(vDraft, D, E, N)));
            voiceBytes.Add(vBytes);
        }

        var input = new CinematicMovieInput(demo, bgmReceipt, voiceBeats);
        var movie = CinematicMovieAssembler.Compose(input, D, E, N, fps, requiredSeconds);
        CinematicMovieAssembler.Verify(movie, E, N).Should().BeTrue();

        // ---- LIVE render ----
        var receipt = CinematicLiveMovieRunner.Render(
            movie:                movie,
            bgmWavBytes:          bgmWavBytes,
            voiceWavBytesPerBeat: voiceBytes,
            outputDir:            outputDir,
            blenderExeAbsPath:    blender!,
            ffmpegExeAbsPath:     ffmpeg!,
            timeout:              TimeSpan.FromMinutes(20),
            d:                    D,
            eExp:                 E,
            n:                    N);

        // ---- Assertions ----
        receipt.Should().NotBeNull();
        receipt.Schema.Should().Be(CinematicLiveMovieReceipt.SchemaTag);
        receipt.ContentMode.Should().Be(CinematicLiveMovieReceipt.ContentModeProceduralStandins);
        receipt.VisualWidthPx.Should().Be(1920);
        receipt.VisualHeightPx.Should().Be(1080);
        receipt.FrameCount.Should().Be((int)(requiredSeconds * CinematicLiveMovieRunner.LiveFramesPerSecond));
        receipt.FramesPerSecond.Should().Be(CinematicLiveMovieRunner.LiveFramesPerSecond);
        receipt.DurationSeconds.Should().Be(requiredSeconds);
        receipt.SourceMovieHashBlake2b.Should().Be(movie.MovieHashBlake2b);
        receipt.FinalMp4Bytes.Should().BeGreaterThan(100_000);
        receipt.FinalMp4HashBlake2b.Should().NotBeNullOrEmpty();
        receipt.SignatureHex.Should().NotBeNullOrEmpty();

        CinematicLiveMovieRunner.Verify(receipt, E, N).Should().BeTrue();

        var finalAbs = Path.Combine(outputDir, receipt.FinalMp4RelPath);
        File.Exists(finalAbs).Should().BeTrue(finalAbs);
        new FileInfo(finalAbs).Length.Should().Be(receipt.FinalMp4Bytes);
    }

    // ----------------------------------------------------------------
    // Fixture helpers (replicated from CinematicMovieAssemblerTests).
    // ----------------------------------------------------------------
    private static byte[][] RealFrames(int count, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            byte v = (byte)(0x10 + i * 0x30);
            for (int j = 0; j < len; j++) arr[i][j] = (byte)((v + j * 7) & 0xFF);
        }
        return arr;
    }

    private static EnsEmotionalTensor SignedTensor(string beatId) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId,
                tension: 0.6, divinity: 0.8, grief: 0.2,
                intimacy: 0.7, awe: 0.9, fear: 0.1,
                hope: 0.9, warPressure: 0.3),
            D, E, N);

    private static FrameBundleReceipt BuildBundle(
        string beatId, int framesPerBeat, IReadOnlyList<byte[]> frames)
    {
        var tensor = SignedTensor(beatId);
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, "krishna"), D, E, N);
        var erm = ErmRenderSigner.Sign(
            ErmRenderSigner.Assemble(tensor, "T7KrishnaArjunaMythology", "N13Sanskrit"), D, E, N);
        var script = RiggedArmatureBpyScript.Sign(
            RiggedArmatureBpyScript.Generate(cms, erm, framesPerBeat), D, E, N);
        return EeveeNextRunner.Sign(
            EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub),
            D, E, N);
    }

    private static CtveDemoAuthorisationReceipt BuildAuthorisation(
        string beatId, IReadOnlyList<byte[]> frames)
    {
        var ens = SignedTensor(beatId);
        var mei = MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(ens, "founders-arc", "bharat-classical"), D, E, N);
        var phash = PlaceholderPHashGuard.Sign(
            PlaceholderPHashGuard.Inspect(beatId, frames), D, E, N);
        var motion = MotionLivenessGuard.Sign(
            MotionLivenessGuard.Inspect(beatId, frames), D, E, N);
        var lipsync = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect(beatId,
                new[]
                {
                    new PhonemeOnset(100, "K"),
                    new PhonemeOnset(200, "R"),
                    new PhonemeOnset(300, "I"),
                },
                new[]
                {
                    new MouthShapeSample(  0, "M"),
                    new MouthShapeSample(100, "O"),
                    new MouthShapeSample(200, "A"),
                    new MouthShapeSample(300, "I"),
                }),
            D, E, N);
        var env = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(beatId, mei, frames), D, E, N);
        var score = CinematicIntegrityScorer.Sign(
            CinematicIntegrityScorer.Score(beatId, phash, motion, lipsync, env, ens, mei), D, E, N);
        return CtveDemoGate.Authorise(beatId, phash, motion, lipsync, env, score, D, E, N);
    }

    private static ThirtySecondDemoComposer.Beat BuildDemoBeat(string beatId, int framesPerBeat)
    {
        var frames = RealFrames(framesPerBeat);
        return new ThirtySecondDemoComposer.Beat(
            BuildBundle(beatId, framesPerBeat, frames),
            BuildAuthorisation(beatId, frames));
    }
}
