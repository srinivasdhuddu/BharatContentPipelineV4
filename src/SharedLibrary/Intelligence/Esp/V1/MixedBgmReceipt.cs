// Bharat Cinema OS - Phase M5 - MixedBgmReceipt.
//
// Sealed signed receipt for the SINGLE mono 22050 Hz 16-bit WAV
// that emerges from mixing the 4 deterministic ESP stems
// (ambient-bass, reverb, harmonic, silence) into one master
// audio file ready for ffmpeg muxing into the M7 30 s mp4.
//
// Cross-binds upstream:
//   - SourceBgmHashBlake2b              = EspBgmReceipt.BgmHashBlake2b
//   - SourceMotifLibraryHashBlake2b     = MotifLibraryReceipt.MotifLibraryHashBlake2b
//   - StemMerklePcmHashBlake2b          = WavBundleReceipt.PcmBytesMerkleHashBlake2b
//   - MixedPcmHashBlake2b               = Blake2b-256 over the mixed
//                                         int16 LE PCM stream
//   - MixedWavBytesHashBlake2b          = Blake2b-256 over the
//                                         full RIFF/PCM .wav byte
//                                         payload (header + data)
//
// Schema tag: cinema.esp.mixed-bgm.v1.

namespace SharedLibrary.Intelligence.Esp.V1;

public sealed record MixedBgmReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double DurationSeconds,
    int SampleRate,
    int ChannelCount,
    int BitDepth,
    int SampleCount,
    string SourceBgmHashBlake2b,
    string SourceMotifLibraryHashBlake2b,
    string StemMerklePcmHashBlake2b,
    string MixedPcmHashBlake2b,
    string MixedWavBytesHashBlake2b,
    string MixedBgmHashBlake2b,
    string Reason,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.esp.mixed-bgm.v1";

    public const int CinemaSampleRate = 22050;
    public const int RequiredChannelCount = 1;
    public const int RequiredBitDepth = 16;

    public const double MinSeconds = 0.1;
    public const double MaxSeconds = 600.0;
}
