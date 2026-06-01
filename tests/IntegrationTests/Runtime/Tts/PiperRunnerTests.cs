// Phase A3 (REAL_CINEMA_OS_LOCK_PLAN) — TTS gate.
//
// Proves:
//   1. PiperRunner.Synthesise produces a signed SpeechClip with a
//      frame-aligned envelope in [0..1000].
//   2. Same (jobId, clipId, text, voice, rate, fps) → byte-equal clip.
//   3. Tamper resistance — flipping one envelope value breaks Verify.
//   4. EnvelopeExtractor is a pure deterministic mapping.
//   5. SpeechToLipSyncBridge produces a signed jaw-driven ActionClip
//      with the same frame count as the SpeechClip envelope.
//   6. ActionScriptEmitter accepts the bridged clip and the emitted
//      script bytes flow through BlenderRunner under the charter triple.
//   7. Honest status: in this CI host Piper is absent → Status =
//      PiperNotAvailableDeterministicPlaceholder.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Runtime.Action.V1;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using SharedLibrary.Intelligence.Runtime.Tts.V1;
using Xunit;

namespace IntegrationTests.Runtime.TtsV1;

[Trait("Phase", "Runtime-Tts-A3")]
public sealed class PiperRunnerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string JobId = "job_phase_a3_tts_test";
    private const string FixedUtcIso = "2026-05-12T12:00:00Z";

    [Fact]
    public void Synthesise_With_No_Piper_Falls_Back_Honestly_And_Signs()
    {
        var clip = PiperRunner.Synthesise(
            JobId, "speech-1", "Hello brother, this is a Phase A3 line.",
            voiceName: "en_US-amy-low", languageTag: "en-US",
            fixedUtcIso: FixedUtcIso, d: D, eExp: E, n: N);

        clip.Schema.Should().Be(SpeechClip.SchemaTag);
        clip.Status.Should().Be(SpeechClipStatus.PiperNotAvailableDeterministicPlaceholder);
        clip.SampleRateHz.Should().Be(22050);
        clip.Channels.Should().Be(1);
        clip.FramesPerSecond.Should().Be(24);
        clip.SampleCount.Should().BeGreaterThan(0);
        clip.FrameCount.Should().Be(clip.EnvelopeThousandths.Length);
        clip.EnvelopeThousandths.Should().OnlyContain(v => v >= 0 && v <= 1000);
        clip.PiperVersionLine.Should().NotBeNullOrWhiteSpace();
        clip.AudioBytesHashBlake2b.Should().HaveLength(64);
        clip.ClipHashBlake2b.Should().HaveLength(64);
        SpeechClipSigner.Verify(clip, E, N).Should().BeTrue();
    }

    [Fact]
    public void Synthesise_Is_Deterministic_On_Replay()
    {
        var a = PiperRunner.Synthesise(JobId, "speech-rep", "Determinism is the contract.",
            "en_US-amy-low", "en-US", FixedUtcIso, D, E, N);
        var b = PiperRunner.Synthesise(JobId, "speech-rep", "Determinism is the contract.",
            "en_US-amy-low", "en-US", FixedUtcIso, D, E, N);
        a.ClipHashBlake2b.Should().Be(b.ClipHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.AudioBytesHashBlake2b.Should().Be(b.AudioBytesHashBlake2b);
        a.EnvelopeThousandths.Should().Equal(b.EnvelopeThousandths);
    }

    [Fact]
    public void Synthesise_Different_Text_Produces_Different_Clip()
    {
        var a = PiperRunner.Synthesise(JobId, "speech-a", "First line.",  "v1", "en-US", FixedUtcIso, D, E, N);
        var b = PiperRunner.Synthesise(JobId, "speech-b", "Second line.", "v1", "en-US", FixedUtcIso, D, E, N);
        a.ClipHashBlake2b.Should().NotBe(b.ClipHashBlake2b);
        a.AudioBytesHashBlake2b.Should().NotBe(b.AudioBytesHashBlake2b);
    }

    [Fact]
    public void Tampered_Envelope_Breaks_Verify()
    {
        var clip = PiperRunner.Synthesise(JobId, "speech-tamper", "Tamper test.",
            "v1", "en-US", FixedUtcIso, D, E, N);
        var bad = clip.EnvelopeThousandths.SetItem(0, 999);
        var tampered = clip with { EnvelopeThousandths = bad };
        SpeechClipSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_AudioHash_Breaks_Verify()
    {
        var clip = PiperRunner.Synthesise(JobId, "speech-tamper-h", "Hash tamper.",
            "v1", "en-US", FixedUtcIso, D, E, N);
        var tampered = clip with { AudioBytesHashBlake2b = new string('A', 64) };
        SpeechClipSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Signer_Refuses_Empty_Text()
    {
        var clip = PiperRunner.Synthesise(JobId, "speech-e", "anything",
            "v1", "en-US", FixedUtcIso, D, E, N);
        var bad = clip with { Text = "", ClipHashBlake2b = "", SignatureHex = "" };
        System.Action act = () => SpeechClipSigner.Sign(bad, D, E, N);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("*text-empty*");
    }

    [Fact]
    public void EnvelopeExtractor_Is_Deterministic_And_In_Range()
    {
        var pcm = DeterministicPlaceholderWaveform.Build("Hello.", "v1", JobId, 22050);
        var env1 = EnvelopeExtractor.Extract(pcm, 22050, 24);
        var env2 = EnvelopeExtractor.Extract(pcm, 22050, 24);
        env1.Should().Equal(env2);
        env1.Length.Should().Be(EnvelopeExtractor.CountFrames(pcm.Length / 2, 22050, 24));
        env1.Should().OnlyContain(v => v >= 0 && v <= 1000);
    }

    [Fact]
    public void EnvelopeExtractor_Rejects_Odd_Byte_Length()
    {
        var pcm = new byte[5];
        System.Action act = () => EnvelopeExtractor.Extract(pcm, 22050, 24);
        act.Should().Throw<System.ArgumentException>().WithMessage("*pcm-bytes-not-even*");
    }

    [Fact]
    public void Bridge_To_LipSync_Produces_Signed_ActionClip_With_Same_FrameCount()
    {
        var speech = PiperRunner.Synthesise(JobId, "speech-bridge", "Lip sync test line.",
            "v1", "en-US", FixedUtcIso, D, E, N);
        var rig = DefaultBipedRig.Build();
        var lip = SpeechToLipSyncBridge.BuildLipSync(speech, rig, "lipsync-bridge", D, E, N);

        lip.Kind.Should().Be(ActionKind.LipSync);
        lip.FrameCount.Should().Be(speech.FrameCount);
        lip.FramesPerSecond.Should().Be(speech.FramesPerSecond);
        ActionClipSigner.Verify(lip, E, N).Should().BeTrue();
    }

    [Fact]
    public void Bridge_LipSync_Script_Flows_Through_BlenderRunner()
    {
        var speech = PiperRunner.Synthesise(JobId, "speech-e2e", "End to end speech to render.",
            "v1", "en-US", FixedUtcIso, D, E, N);
        var rig = DefaultBipedRig.Build();
        var lip = SpeechToLipSyncBridge.BuildLipSync(speech, rig, "lipsync-e2e", D, E, N);
        var script = ActionScriptEmitter.Emit(lip, rig);

        var artifact = BlenderRunner.Render(JobId, script, FixedUtcIso, D, E, N);
        artifact.ScriptHashBlake2b.Should().Be(ActionScriptEmitter.Hash(script));
        artifact.Status.Should().Match(s =>
            s == RenderedArtifactStatus.RenderedByBlender45 ||
            s == RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder);
        RenderedArtifactSigner.Verify(artifact, E, N).Should().BeTrue();
    }

    [Fact]
    public void PiperProbe_Reports_Honestly_On_Missing_Binary()
    {
        PiperProbe.TryGetVersionLine("piper-definitely-does-not-exist-xyz").Should().BeNull();
        PiperProbe.IsAvailable("piper-definitely-does-not-exist-xyz").Should().BeFalse();
    }

    [Fact]
    public void Synthesise_DurationMillis_Matches_SampleMath()
    {
        var clip = PiperRunner.Synthesise(JobId, "speech-dur", "Duration check.",
            "v1", "en-US", FixedUtcIso, D, E, N);
        var expected = (int)((long)clip.SampleCount * 1000L / clip.SampleRateHz);
        clip.DurationMillis.Should().Be(expected);
    }
}
