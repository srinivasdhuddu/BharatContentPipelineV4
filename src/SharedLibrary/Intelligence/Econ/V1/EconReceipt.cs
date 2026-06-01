// Bharat Cinema OS · E21 — Iteration Economy.
// Pre-flight forecast (compute-min, watts, $-equivalent) per render
// + budget gate + forecast-vs-actual delta — all in one signed receipt.

namespace SharedLibrary.Intelligence.Econ.V1;

public sealed record EconReceipt(
    string Schema,
    string JobId,
    string KindTag,
    long ForecastComputeMinutesMicro,
    long ForecastWattsMicro,
    long ForecastDollarMicro,
    long BudgetComputeMinutesMicro,
    long BudgetWattsMicro,
    long BudgetDollarMicro,
    long ActualComputeMinutesMicro,
    long ActualWattsMicro,
    long ActualDollarMicro,
    long DeltaComputeMinutesMicro,
    long DeltaWattsMicro,
    long DeltaDollarMicro,
    bool BudgetPassed,
    string ReasonCode,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.econ.receipt.v1";
    public const string ReasonAllowed = "allowed";
    public const string ReasonBlockedCompute = "blocked-compute-over-budget";
    public const string ReasonBlockedWatts = "blocked-watts-over-budget";
    public const string ReasonBlockedDollar = "blocked-dollar-over-budget";
}
