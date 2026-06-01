// Bharat Cinema OS · E39 — Cinematic Memory Residue (CMR).
// After each beat a signed residue biases the next scene's ENS:
// post-tragedy slower pacing, desaturated palette, music restraint.

namespace SharedLibrary.Intelligence.Cmr.V1;

public sealed record CmrResidueReceipt(
    string Schema,
    string SourceBeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double PacingSlowdown,
    double PaletteDesaturation,
    double MusicRestraint,
    double BiasMagnitude,
    string SourceTensorHashBlake2b,
    string ResidueHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cmr.residue.v1";
}
