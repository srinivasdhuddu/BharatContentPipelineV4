// Bharat Cinema OS · Tier 10.3 · Movie Delivery Manifest record.
// Single per-movie signed deliverable that binds the entire ACPBR-grounded
// render + audio pipeline into one envelope. This is what a downstream
// distribution system would consume to render+master one movie end-to-end.
//
// Chain referenced by hash:
//   MovieCompositionV5  → ENS-grounded composition
//   Render packet       → engine knobs
//   Lighting directive  → 3-point per beat
//   Fog directive       → volumetric per beat
//   BeatSceneAssembly   → render-side weld
//   Blender emit        → Python text per beat
//   Audio score         → per-beat tempo/key/dyn/perc/drone/reverb

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrMovieDeliveryManifest(
    string                Schema,
    string                MovieId,
    long                  BeatCount,
    string                MovieV5HashHex,
    string                RenderPacketHashHex,
    string                LightingPacketHashHex,
    string                FogPacketHashHex,
    string                BeatSceneAssemblyHashHex,
    string                BlenderEmitHashHex,
    string                AudioScoreHashHex,
    IReadOnlyList<string> ReasonTrace,
    string                ManifestHashBlake2bHex,
    string                SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.movie.delivery.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 5;
}
