// Bharat Cinema OS - Phase UAT - OneVideoUatReceipt.
//
// Records the human acceptor's signed verdict over a
// OneVideoWitnessReceipt. Brother is the sole acceptor for the
// launch cell (T7-krishna-arjuna, N1-telugu, // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
// F1-full-3d-runtime-cinema).
//
// Honesty axes (vow 8):
//   * AcceptorId           - who signed off (constants below).
//   * Decision             - "accepted" | "rejected".
//   * WitnessMode (mirror) - copied straight off the bound
//                            witness so a UAT receipt can be
//                            audited without rehydrating the
//                            witness chain. Downstream
//                            (Grand UX, Deploy) gates on this
//                            mirror to refuse charter-stub
//                            UATs.
// Record(...) NEVER forges acceptor or decision; the caller
// supplies them and the kernel signs over them verbatim.
//
// Schema tag: cinema.uat.onevideo.v1.

namespace SharedLibrary.Intelligence.Uat.V1;

public sealed record OneVideoUatReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    string AcceptorId,
    string Decision,
    string Notes,
    string WitnessMode,
    string LaunchHashBlake2b,
    string WitnessHashBlake2b,
    string Mp4HashBlake2b,
    string WavHashBlake2b,
    string BindingHashBlake2b,
    string Reason,
    string UatHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.uat.onevideo.v1";

    // Locked launch cell - mirrors L6 + L-WIT.
    public const string UatStoryAxisTag = "T7-krishna-arjuna"; // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
    public const string UatNativityAxisTag = "N1-telugu";
    public const string UatFormatAxisTag = "F1-full-3d-runtime-cinema";

    // Acceptor constants.
    public const string AcceptorBrother = "brother";

    // Decision constants.
    public const string DecisionAccepted = "accepted";
    public const string DecisionRejected = "rejected";

    // Stage tags.
    public const string StageNone = "none";
    public const string StageInput = "input";
    public const string StageWitnessSignature = "witness-signature";
    public const string StageStoryAxis = "story-axis-tag";
    public const string StageNativityAxis = "nativity-axis-tag";
    public const string StageFormatAxis = "format-axis-tag";
    public const string StageAcceptor = "acceptor";
    public const string StageDecision = "decision";
    public const string StageWitnessMode = "witness-mode";
    public const string StageAcceptance = "acceptance";
}
