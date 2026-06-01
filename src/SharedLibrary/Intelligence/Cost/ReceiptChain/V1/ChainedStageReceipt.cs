// Bharat Cinema OS · Tier 2.9 · ChainedStageReceipt.
//
// One of the five chained per-stage receipts. PrevReceiptHashBlake2b
// is the empty-string sentinel for the genesis (stage-1 Plan) and the
// previous receipt's ReceiptHashBlake2b for stages 2..5. Sealed
// primary-ctor only.

namespace SharedLibrary.Intelligence.Cost.ReceiptChain.V1;

public sealed record ChainedStageReceipt(
    string    Schema,
    int       StageOrdinal,
    string    StageName,
    string    JobId,
    string    StageId,
    long      Seed,
    string    KernelTraceId,
    string    PrevReceiptHashBlake2b,
    string    StageOutputHashBlake2b,
    CostEntry Cost,
    string    ReceiptHashBlake2b,
    string    SignatureHex)
{
    public const string SchemaTag = "cinema.cost.receipt-chain.stage.v1";

    public const string StagePlan    = "plan";
    public const string StageCompose = "compose";
    public const string StageRender  = "render";
    public const string StageScore   = "score";
    public const string StageReflect = "reflect";

    public const int StageOrdinalPlan    = 1;
    public const int StageOrdinalCompose = 2;
    public const int StageOrdinalRender  = 3;
    public const int StageOrdinalScore   = 4;
    public const int StageOrdinalReflect = 5;

    public const int ChainLength = 5;

    public const string GenesisPrevHash = "";
}
