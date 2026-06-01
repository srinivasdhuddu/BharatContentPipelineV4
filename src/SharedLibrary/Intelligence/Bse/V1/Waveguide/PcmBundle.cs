// Bharat Cinema OS · N7 sub-step N7.4 · PcmBundle.
//
// Signed receipt for a render. Raw PCM is NOT carried — only its
// Blake2b-256 hash. The PCM is replayable on demand from
// (ScoreHashBlake2b, ParamsHashBlake2b, Seed). This keeps bundles
// small and is what makes the determinism contract enforceable.
//
// Charter Rule 13: SampleRate, SampleCount, ChannelCount only.
// No `frame*` names.

namespace SharedLibrary.Intelligence.Bse.V1.Waveguide;

public sealed record PcmBundle(
    string Schema,
    string SceneNodeId,
    string ScoreHashBlake2b,
    string ParamsHashBlake2b,
    string InstrumentTag,
    int    SampleRate,
    int    ChannelCount,
    int    SampleCount,
    long   Seed,
    string PcmHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bse.pcm.v1";
}
