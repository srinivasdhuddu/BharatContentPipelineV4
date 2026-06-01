// Bharat Cinema OS · Tier 3.3 (BE-13) · Mythic Symbol Engine substrate.
//
// Sealed records + pure-static evaluator. Substrate v1 minimum:
//  - 16 SymbolId enum (Bharat Cinema canon + brother-tunable extensions).
//  - SymbolEffect: bounded bias on a named target channel.
//  - SymbolOperator: SymbolId → effects (deterministic, signed manifest).
//  - SymbolManifest: ordered registry + Blake2b/RSA signature.
//  - SymbolContext: active (symbol, intensity ∈ [0,1]) tuples at a frame.
//  - MseEvaluator: deterministic application (closed-form, ordinal-sorted,
//    NO LLM, NO randomness). Refuses unknown symbols + tampered manifest.
//
// Charter Ns: "cinema.metaphysics.mse.evaluator" /
//             "cinema.metaphysics.mse.manifest".

namespace SharedLibrary.Intelligence.Mse.V1;

public enum SymbolId
{
    Lotus            = 1,
    RiverCrossing    = 2,
    Eclipse          = 3,
    LampFlame        = 4,
    BrokenWheel      = 5,
    BowAndArrow      = 6,
    SacredFire       = 7,
    Conch            = 8,
    MountainPeak     = 9,
    Banyan           = 10,
    Moonrise         = 11,
    Sunrise          = 12,
    Ashes            = 13,
    Footprint        = 14,
    Throne           = 15,
    CrossroadsTree   = 16,
}

public sealed record SymbolEffect(
    string Target,
    double NominalBias,
    double LowerBound,
    double UpperBound)
{
    public const string SchemaTag = "cinema.metaphysics.mse.effect.v1";
}

public sealed record SymbolOperator(
    SymbolId Id,
    int      Ordinal,
    System.Collections.Generic.IReadOnlyList<SymbolEffect> Effects)
{
    public const string SchemaTag = "cinema.metaphysics.mse.operator.v1";
}

public sealed record SymbolManifest(
    string Schema,
    System.Collections.Generic.IReadOnlyList<SymbolOperator> Operators,
    string ContentIdBlake2b,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag         = "cinema.metaphysics.mse.manifest.v1";
    public const int    LockedSymbolCount = 16;
}

public sealed record SymbolActivation(
    SymbolId Id,
    int      Ordinal,
    double   Intensity)
{
    public const string SchemaTag    = "cinema.metaphysics.mse.activation.v1";
    public const double IntensityMin = 0.0;
    public const double IntensityMax = 1.0;
}

public sealed record SymbolContext(
    string FrameRef,
    System.Collections.Generic.IReadOnlyList<SymbolActivation> Active)
{
    public const string SchemaTag = "cinema.metaphysics.mse.context.v1";
}

public sealed record MseBiasReceipt(
    string Schema,
    string FrameRef,
    System.Collections.Generic.IReadOnlyList<SymbolActivation> Active,
    System.Collections.Generic.IReadOnlyDictionary<string, double> ResolvedBias,
    string ManifestContentId,
    string ContentIdBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.metaphysics.mse.bias-receipt.v1";
}
