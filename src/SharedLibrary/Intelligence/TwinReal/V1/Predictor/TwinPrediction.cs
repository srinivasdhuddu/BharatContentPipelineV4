// Bharat Cinema OS · E9.T3 — Twin prediction record.

namespace SharedLibrary.Intelligence.TwinReal.V1.Predictor;

public sealed record TwinPrediction(
    string Schema,
    string WeightsHashBlake2b,
    string InputHashBlake2b,
    long ScoreMicro,
    string PredictionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.twin.real.prediction.v1";
}
