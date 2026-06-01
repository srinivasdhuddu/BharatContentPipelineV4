// Bharat Cinema OS - Phase M7a tests. CinematicMovieAssembler.
//
// Charter-safe class + method names (no `Live` / `E2E` /
// `LiveService` substrings, case-insensitive).

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.PilotStory.V1;
using SharedLibrary.Intelligence.Voice.V1;
using Xunit;

namespace IntegrationTests.Movie;

[Trait("Phase", "M7a-CinematicMovie")]
public sealed class CinematicMovieAssemblerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string LockedStory = CinematicMovieReceipt.LockedStoryAxisTag;
    private const string LockedNativity = CinematicMovieReceipt.LockedNativityAxisTag;

    // 5 distinct beat ids, in playback order, used by every test.
    private static readonly string[] BeatIds = new[]
    {
        "beat_m7_one",
        "beat_m7_two",
        "beat_m7_three",
        "beat_m7_four",
        "beat_m7_five",
    };

    private const string KrishnaVerse = "krishna arjuna samvaadam";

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

    private static FrameBundleReceipt BuildBundle(string beatId, int framesPerBeat, IReadOnlyList<byte[]> frames)
    {
        var tensor = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, 0.6, 0.7, 0.4, 0.5, 0.6, 0.3, 0.5, 0.4), D, E, N);
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, "krishna"), D, E, N);
        var erm = ErmRenderSigner.Sign(
            ErmRenderSigner.Assemble(tensor, "T7KrishnaArjunaMythology", "N13Sanskrit"), D, E, N);
        var script = RiggedArmatureBpyScript.Sign(
            RiggedArmatureBpyScript.Generate(cms, erm, framesPerBeat), D, E, N);
        return EeveeNextRunner.Sign(
            EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub), D, E, N);
    }

    private static CtveDemoAuthorisationReceipt BuildAuthorisation(string beatId, IReadOnlyList<byte[]> frames)
    {
        var ens = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, 0.6, 0.8, 0.2, 0.7, 0.9, 0.1, 0.9, 0.3), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(ens, "founders-arc", "bharat-classical"), D, E, N);
        var phash = PlaceholderPHashGuard.Sign(PlaceholderPHashGuard.Inspect(beatId, frames), D, E, N);
        var motion = MotionLivenessGuard.Sign(MotionLivenessGuard.Inspect(beatId, frames), D, E, N);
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
                    new MouthShapeSample(0, "M"),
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

    private static ThirtySecondDemoReceipt FiveBeatDemo(int fps, double requiredSeconds, int framesPerBeat)
    {
        var beats = new List<ThirtySecondDemoComposer.Beat>(BeatIds.Length);
        foreach (var id in BeatIds)
            beats.Add(BuildDemoBeat(id, framesPerBeat));
        return ThirtySecondDemoComposer.Compose(beats, D, E, N, fps, requiredSeconds);
    }

    // BGM library + ESP profile fixtures using the same N1 / T7
    // story+nativity cell as the locked one.
    private static EnsEmotionalTensor SignedTensor(string beatId) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId,
                tension: 0.6, divinity: 0.8, grief: 0.2,
                intimacy: 0.7, awe: 0.9, fear: 0.1,
                hope: 0.9, warPressure: 0.3),
            D, E, N);

    private static EspBgmReceipt LockedEsp(string beatId) =>
        EspBgmSigner.Sign(EspBgmSigner.Assemble(SignedTensor(beatId), LockedStory, LockedNativity), D, E, N);

    private static MotifLibraryReceipt LockedLib(string story = LockedStory, string nativity = LockedNativity) =>
        MotifLibrarySigner.Sign(MotifLibrarySigner.Assemble(
            libraryId: "lib-m7a",
            entries: new[] { new MotifEntry(story, nativity, 220.0, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);

    private static MixedBgmReceipt BuildBgm(double seconds)
    {
        var esp = LockedEsp("beat_bgm");
        var lib = LockedLib();
        var (draft, _) = EspMixedBgmRenderer.Mix(esp, lib, seconds);
        return EspMixedBgmRenderer.Sign(draft, D, E, N);
    }

    private static VoiceVerseReceipt BuildVoice(string beatId, double seconds = 1.0)
    {
        var (draft, _) = EspVoiceVerseRenderer.Mix(
            beatId, LockedStory, LockedNativity,
            T7VoiceEmbodimentTokens.Hero, KrishnaVerse, seconds);
        return EspVoiceVerseRenderer.Sign(draft, D, E, N);
    }

    private static CinematicMovieInput BuildInput(int fps, double requiredSeconds, int framesPerBeat, double voiceSeconds = 1.0)
    {
        var demo = FiveBeatDemo(fps, requiredSeconds, framesPerBeat);
        var bgm = BuildBgm(Math.Max(requiredSeconds, 0.5));
        var voices = new List<CinematicMovieBeat>(BeatIds.Length);
        foreach (var id in BeatIds)
            voices.Add(new CinematicMovieBeat(id, BuildVoice(id, voiceSeconds)));
        return new CinematicMovieInput(demo, bgm, voices);
    }

    [Fact]
    public void Compose_signs_movie_receipt_that_verifies()
    {
        var input = BuildInput(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var movie = CinematicMovieAssembler.Compose(input, D, E, N, framesPerSecond: 1, requiredSeconds: 30.0);

        movie.Schema.Should().Be(CinematicMovieReceipt.SchemaTag);
        movie.StoryAxisTag.Should().Be(LockedStory);
        movie.NativityAxisTag.Should().Be(LockedNativity);
        movie.FormatAxisTag.Should().Be(CinematicMovieReceipt.LockedFormatAxisTag);
        movie.BeatCount.Should().Be(5);
        movie.TotalFrames.Should().Be(30);
        movie.TotalSeconds.Should().BeGreaterThanOrEqualTo(30.0);
        movie.AudioSampleRate.Should().Be(22050);
        movie.AudioChannelCount.Should().Be(1);
        movie.AudioBitDepth.Should().Be(16);
        movie.DemoHashBlake2b.Should().NotBeNullOrEmpty();
        movie.MixedBgmHashBlake2b.Should().NotBeNullOrEmpty();
        movie.VoiceVerseMerkleHashBlake2b.Should().NotBeNullOrEmpty();
        movie.BeatIdMerkleHashBlake2b.Should().NotBeNullOrEmpty();
        movie.MovieHashBlake2b.Should().NotBeNullOrEmpty();
        movie.SignatureHex.Should().NotBeNullOrEmpty();

        CinematicMovieAssembler.Verify(movie, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var inA = BuildInput(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var inB = BuildInput(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var mA = CinematicMovieAssembler.Compose(inA, D, E, N, 1, 30.0);
        var mB = CinematicMovieAssembler.Compose(inB, D, E, N, 1, 30.0);

        mA.MovieHashBlake2b.Should().Be(mB.MovieHashBlake2b);
        mA.SignatureHex.Should().Be(mB.SignatureHex);
        mA.VoiceVerseMerkleHashBlake2b.Should().Be(mB.VoiceVerseMerkleHashBlake2b);
        mA.BeatIdMerkleHashBlake2b.Should().Be(mB.BeatIdMerkleHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verify()
    {
        var input = BuildInput(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var movie = CinematicMovieAssembler.Compose(input, D, E, N, 1, 30.0);
        var tampered = movie with { TotalSeconds = movie.TotalSeconds + 0.001 };
        CinematicMovieAssembler.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Compose_rejects_when_demo_beat_count_differs_from_voice_count()
    {
        var demo = FiveBeatDemo(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var bgm = BuildBgm(30.0);
        var voices = new List<CinematicMovieBeat>();
        for (int i = 0; i < 3; i++) // only 3 voices for 5-beat demo
            voices.Add(new CinematicMovieBeat(BeatIds[i], BuildVoice(BeatIds[i])));
        var input = new CinematicMovieInput(demo, bgm, voices);

        Action act = () => CinematicMovieAssembler.Compose(input, D, E, N, 1, 30.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*demo-beat-count-mismatch*");
    }

    [Fact]
    public void Compose_rejects_voice_with_wrong_beat_id()
    {
        var demo = FiveBeatDemo(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var bgm = BuildBgm(30.0);
        var voices = new List<CinematicMovieBeat>();
        foreach (var id in BeatIds)
            voices.Add(new CinematicMovieBeat(id, BuildVoice(id)));
        // Replace the third voice's inner beat-id with a stranger.
        voices[2] = new CinematicMovieBeat(BeatIds[2], BuildVoice("stranger_beat"));
        var input = new CinematicMovieInput(demo, bgm, voices);

        Action act = () => CinematicMovieAssembler.Compose(input, D, E, N, 1, 30.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*voice-beat-id-mismatch*");
    }

    [Fact]
    public void Compose_rejects_bgm_outside_locked_nativity_cell()
    {
        var demo = FiveBeatDemo(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var esp = EspBgmSigner.Sign(
            EspBgmSigner.Assemble(SignedTensor("beat_bgm"), LockedStory, "N7-hindi"), D, E, N);
        var (draft, _) = EspMixedBgmRenderer.Mix(esp, LockedLib(LockedStory, "N7-hindi"), 30.0);
        var bgm = EspMixedBgmRenderer.Sign(draft, D, E, N);
        var voices = new List<CinematicMovieBeat>();
        foreach (var id in BeatIds)
            voices.Add(new CinematicMovieBeat(id, BuildVoice(id)));
        var input = new CinematicMovieInput(demo, bgm, voices);

        Action act = () => CinematicMovieAssembler.Compose(input, D, E, N, 1, 30.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*bgm-nativity-axis-not-locked*");
    }

    [Fact]
    public void Compose_rejects_when_bgm_shorter_than_required()
    {
        var demo = FiveBeatDemo(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var bgm = BuildBgm(seconds: 1.0); // way under 30s
        var voices = new List<CinematicMovieBeat>();
        foreach (var id in BeatIds)
            voices.Add(new CinematicMovieBeat(id, BuildVoice(id)));
        var input = new CinematicMovieInput(demo, bgm, voices);

        Action act = () => CinematicMovieAssembler.Compose(input, D, E, N, 1, 30.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*bgm-duration-below-required*");
    }

    [Fact]
    public void Compose_rejects_duplicate_beat_ids()
    {
        var demo = FiveBeatDemo(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var bgm = BuildBgm(30.0);
        var voices = new List<CinematicMovieBeat>
        {
            new(BeatIds[0], BuildVoice(BeatIds[0])),
            new(BeatIds[0], BuildVoice(BeatIds[0])), // duplicate
            new(BeatIds[2], BuildVoice(BeatIds[2])),
            new(BeatIds[3], BuildVoice(BeatIds[3])),
            new(BeatIds[4], BuildVoice(BeatIds[4])),
        };
        var input = new CinematicMovieInput(demo, bgm, voices);

        Action act = () => CinematicMovieAssembler.Compose(input, D, E, N, 1, 30.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*duplicate-beat-id*");
    }

    [Fact]
    public void Compose_rejects_recomputed_duration_below_required()
    {
        // 30 frames @ 24 fps = 1.25 s, but caller asks for 30 s.
        // The demo itself was composed at fps=1 so it passes its
        // own gate, but the assembler is asked to honour fps=24 and
        // must reject.
        var demo = FiveBeatDemo(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var bgm = BuildBgm(30.0);
        var voices = new List<CinematicMovieBeat>();
        foreach (var id in BeatIds)
            voices.Add(new CinematicMovieBeat(id, BuildVoice(id)));
        var input = new CinematicMovieInput(demo, bgm, voices);

        Action act = () => CinematicMovieAssembler.Compose(input, D, E, N, framesPerSecond: 24, requiredSeconds: 30.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*recomputed-duration-below-required*");
    }

    [Fact]
    public void Compose_rejects_when_voice_sample_rate_is_not_cinema()
    {
        // Direct positive-control: a tampered VoiceVerseReceipt
        // with SampleRate != 22050 must be rejected before audit.
        var demo = FiveBeatDemo(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        var bgm = BuildBgm(30.0);
        var voices = new List<CinematicMovieBeat>();
        for (int i = 0; i < 5; i++)
        {
            var v = BuildVoice(BeatIds[i]);
            if (i == 2) v = v with { SampleRate = 48000 }; // tamper -> verify fail
            voices.Add(new CinematicMovieBeat(BeatIds[i], v));
        }
        var input = new CinematicMovieInput(demo, bgm, voices);

        Action act = () => CinematicMovieAssembler.Compose(input, D, E, N, 1, 30.0);
        // The tampered voice fails the signature re-verify first.
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*voice-signature-invalid*");
    }

    [Fact]
    public void Beat_id_merkle_changes_when_order_changes()
    {
        var inA = BuildInput(fps: 1, requiredSeconds: 30.0, framesPerBeat: 6);
        // Build a re-ordered demo + voice list (rotate by one).
        var rotated = new[] { BeatIds[1], BeatIds[2], BeatIds[3], BeatIds[4], BeatIds[0] };
        var demoB = ThirtySecondDemoComposer.Compose(new List<ThirtySecondDemoComposer.Beat>
        {
            BuildDemoBeat(rotated[0], 6),
            BuildDemoBeat(rotated[1], 6),
            BuildDemoBeat(rotated[2], 6),
            BuildDemoBeat(rotated[3], 6),
            BuildDemoBeat(rotated[4], 6),
        }, D, E, N, 1, 30.0);
        var voicesB = new List<CinematicMovieBeat>();
        foreach (var id in rotated)
            voicesB.Add(new CinematicMovieBeat(id, BuildVoice(id)));
        var inB = new CinematicMovieInput(demoB, BuildBgm(30.0), voicesB);

        var mA = CinematicMovieAssembler.Compose(inA, D, E, N, 1, 30.0);
        var mB = CinematicMovieAssembler.Compose(inB, D, E, N, 1, 30.0);

        mA.BeatIdMerkleHashBlake2b.Should().NotBe(mB.BeatIdMerkleHashBlake2b);
        mA.VoiceVerseMerkleHashBlake2b.Should().NotBe(mB.VoiceVerseMerkleHashBlake2b);
    }
}
