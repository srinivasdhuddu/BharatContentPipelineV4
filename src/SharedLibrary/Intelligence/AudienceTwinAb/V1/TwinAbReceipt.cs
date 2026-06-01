// Bharat Cinema OS · Tier 2.11 · TwinAbReceipt.
//
// A/B counterfactual receipt for the Audience Subconscious Twin.
// Carries actual projection vs counterfactual projection (one
// FieldAxis inverted) plus L1 divergence. Sealed primary-ctor only.

namespace SharedLibrary.Intelligence.AudienceTwinAb.V1;

public sealed record TwinAbReceipt(
    string Schema,
    string FieldHashBlake2b,
    string InvertedAxisName,
    double ActualValence,
    double ActualArousal,
    double ActualResonance,
    double CounterfactualValence,
    double CounterfactualArousal,
    double CounterfactualResonance,
    double DivergenceL1,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.twin.ab.v1";

    public const double MinDivergenceL1 = 0.01;
}
