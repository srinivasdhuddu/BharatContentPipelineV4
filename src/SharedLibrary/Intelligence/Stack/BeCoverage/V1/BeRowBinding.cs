// Bharat Cinema OS · BE-1..BE-22 coverage row binding (signed).
//
// One signed binding per Bharat-Engine row. The set of 22 bindings is
// the receipt for the standing promise (Task A42 / TASK_BE_COVERAGE_SUFFICIENCY.md):
// every BE row has either a shipped tool or a locked tool in the stack,
// with a documented owning-task file — no gap, no surprise mid-impl.
//
// Schema = "rcos.stack.be-coverage.row.v1".
//
// Reason-trace Ns = "rcos.stack.be-coverage.row".

namespace SharedLibrary.Intelligence.Stack.BeCoverage.V1;

public sealed record BeRowBinding(
    string Schema,
    int    BeId,                  // 1..22 strict
    string Name,                  // human-readable engine row label
    string Layer,                 // L1 / L4 phase tag from AIM docs
    string OwningTaskRelativePath,// repo-relative-forward-slash; "" iff held
    string ShipStatus,            // shipped | partially-shipped | locked | not-started | held
    string PrimaryTool,           // e.g. ".NET 10 / C# RARG compiler"
    string OwnerService,          // e.g. "OrchestratorService"
    string HonestGap,             // non-empty unless shipStatus == shipped
    string RowHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.stack.be-coverage.row.v1";

    public const string StatusShipped          = "shipped";
    public const string StatusPartiallyShipped = "partially-shipped";
    public const string StatusLocked           = "locked";
    public const string StatusNotStarted       = "not-started";
    public const string StatusHeld             = "held";
}
