// Bharat Cinema OS · E38 — Emotional Sound Physics (ESP).
// BGM emerges from ENS tensor; signed per beat ⊗ cell.

namespace SharedLibrary.Intelligence.Esp.V1;

/// <summary>
/// Signed BGM-physics receipt: ambient bass / reverb depth /
/// harmonic instability / silence distribution derived from ENS.
/// </summary>
public sealed record EspBgmReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double AmbientBass,
    double ReverbDepth,
    double HarmonicInstability,
    double SilenceDistribution,
    string SourceTensorHashBlake2b,
    string BgmHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.esp.bgm.v1";
}
