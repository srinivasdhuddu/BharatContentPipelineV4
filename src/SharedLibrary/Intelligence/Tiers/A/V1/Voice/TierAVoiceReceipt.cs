// Bharat Cinema OS Â· E1.T4 â€” Tier A voice receipt (signed).

namespace SharedLibrary.Intelligence.Tiers.A.V1.Voice;

public sealed record TierAVoiceReceipt(
    string Schema,
    string RequestHashBlake2b,
    string AudioBytesHashBlake2b,
    int SampleCount,
    int SampleRateHz,
    int Channels,
    string VoiceTag,
    string LanguageTag,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tier.a.real.voice.receipt.v1";
}
