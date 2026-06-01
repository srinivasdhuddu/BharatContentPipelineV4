// Bharat Cinema OS · E45 — Runtime VFX Intelligence (RVI).

namespace SharedLibrary.Intelligence.Rvi.V1;

public sealed record RviVfxReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double AuraIntensity,
    double ParticleEmission,
    double VolumetricEnergy,
    double DestructionIntensity,
    string SourceTensorHashBlake2b,
    string VfxHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rvi.vfx.v1";
}
