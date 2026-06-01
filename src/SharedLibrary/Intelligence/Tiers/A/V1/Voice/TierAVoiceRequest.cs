// Bharat Cinema OS Â· E1.T4 â€” Tier A voice request (signed).

namespace SharedLibrary.Intelligence.Tiers.A.V1.Voice;

public sealed record TierAVoiceRequest(
    string Schema,
    string ShotId,
    string Transcript,
    string LanguageTag,
    string VoiceTag,
    long Seed,
    int SampleRateHz,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.a.real.voice.request.v1";
}
