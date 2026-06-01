// Bharat Cinema OS · E36 — Mythic Environment Intelligence (MEI).
// Procedural environment reaction to ENS tensor. Signed per cell.

namespace SharedLibrary.Intelligence.Mei.V1;

/// <summary>
/// Signed environment-reaction receipt for one ENS beat ⊗ matrix cell.
/// </summary>
public sealed record MeiEnvironmentReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double WindIntensity,
    double ParticleDensity,
    double VolumetricFogDensity,
    double WaterTurbulence,
    double LightDensity,
    string SourceTensorHashBlake2b,
    string EnvironmentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.mei.environment.v1";
}
