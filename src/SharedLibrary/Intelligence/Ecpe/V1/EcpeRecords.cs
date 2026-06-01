// Bharat Cinema OS · Tier 3.2 (BE-12) · Emotional Continuum Physics
// Engine substrate (ECPE).
//
// Minimal v1 of the BE-12 propagator from AIM §20. Treats emotion as
// a 9-channel field over the 9 Natyashastra rasas. Each channel value
// ∈ [0,1] (single-cell summary; volumetric Vector3Int grid extension
// is a Stage-2 lift). Pure-static deterministic propagator with decay
// + ordinal-sorted impulse application. NO LLM. NO randomness.
//
// Charter: sealed records, primary-ctor only, charter RSA (D=2753
// E=17 N=3233). Ns "cinema.metaphysics.ecpe.propagator".

namespace SharedLibrary.Intelligence.Ecpe.V1;

public enum EmotionFieldId
{
    Bhaya     = 1,  // Fear
    Karuna    = 2,  // Compassion / Sorrow
    Shanta    = 3,  // Peace
    Rudra     = 4,  // Wrath
    Vira      = 5,  // Heroic
    Hasya     = 6,  // Mirth
    Adbhuta   = 7,  // Wonder
    Bibhatsa  = 8,  // Disgust
    Shringara = 9,  // Love / Beauty
}

public sealed record EmotionField(
    double Bhaya,
    double Karuna,
    double Shanta,
    double Rudra,
    double Vira,
    double Hasya,
    double Adbhuta,
    double Bibhatsa,
    double Shringara)
{
    public const string SchemaTag    = "cinema.metaphysics.ecpe.field.v1";
    public const int    ChannelCount = 9;
    public const double ChannelMin   = 0.0;
    public const double ChannelMax   = 1.0;

    public double[] AsArray() => new[]
    {
        Bhaya, Karuna, Shanta, Rudra, Vira, Hasya, Adbhuta, Bibhatsa, Shringara,
    };
}

public sealed record EmotionImpulse(
    EmotionFieldId Field,
    int            FieldOrdinal,
    double         Intensity,
    long           TimestampLogical)
{
    public const string SchemaTag      = "cinema.metaphysics.ecpe.impulse.v1";
    public const double IntensityMin   = 0.0;
    public const double IntensityMax   = 1.0;
}

public sealed record EcpeStepReceipt(
    string Schema,
    string FrameRef,
    EmotionField PreField,
    System.Collections.Generic.IReadOnlyList<EmotionImpulse> Impulses,
    EmotionField PostField,
    double DecayLambda,
    double TotalImpulseMass,
    string ContentIdBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag      = "cinema.metaphysics.ecpe.step-receipt.v1";
    public const double DecayLambdaMin = 0.0;
    public const double DecayLambdaMax = 0.5;  // Courant-stability bound
}
