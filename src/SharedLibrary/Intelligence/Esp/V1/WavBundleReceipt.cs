// Bharat Cinema OS - Epic L2 - WavBundleReceipt.
//
// Signed bundle of real PCM bytes for the 4 ESP BGM stems
// (ambient-bass, reverb, harmonic, silence-distribution).
//
// Retires debt D-BGM: prior to L2 the ESP layer emitted only a
// descriptor (4 scalars). L2 binds those scalars + a signed
// motif library to actually-generated 16-bit PCM bytes, then
// merkles + signs them. F1 launch consumes the WAV bytes via
// the gated Render(...) live path.

namespace SharedLibrary.Intelligence.Esp.V1;

public sealed record WavBundleReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    string BackendKind,
    double DurationSeconds,
    int SampleRate,
    int ChannelCount,
    int BitDepth,
    int StemCount,
    int SamplesPerStem,
    string SourceBgmHashBlake2b,
    string SourceMotifLibraryHashBlake2b,
    string PcmBytesMerkleHashBlake2b,
    string WavBundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.esp.wav.v1";

    /// <summary>Deterministic in-process PCM synth used by the charter suite.</summary>
    public const string BackendDeterministicSynth = "deterministic-synth";

    /// <summary>Real engine synth gated on RUN_REAL_RENDER=1 (writes .wav files).</summary>
    public const string BackendLiveSynth = "live-synth";

    public const string StemAmbientBass = "ambient-bass";
    public const string StemReverb = "reverb";
    public const string StemHarmonic = "harmonic";
    public const string StemSilence = "silence";

    public const int FixedStemCount = 4;
    public const int DefaultSampleRate = 22050;
    public const int DefaultChannelCount = 1;
    public const int DefaultBitDepth = 16;
}
