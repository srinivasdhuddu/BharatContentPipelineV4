// Bharat Cinema OS · N7 sub-step N7.2 · WaveguideParams.
//
// Sealed signed record carrying brother-locked physical parameters
// for one instrument. v0 ParamsBodyJson is an opaque JSON blob;
// the kernel for `bse-sitar-v0` reads two parameters: stringDamping
// (0..1) and excitationGainBp (0..10000 basis points).
//
// Charter Rule 13: no pixel/video/frame on property names.

namespace SharedLibrary.Intelligence.Bse.V1.Waveguide;

public sealed record WaveguideParams(
    string Schema,
    string InstrumentTag,
    int    SampleRate,
    int    ChannelCount,
    string ParamsBodyJson,
    string ParamsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bse.waveguide.params.v1";
}
