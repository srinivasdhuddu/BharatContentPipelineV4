// Bharat Cinema OS · Tier 4.8 · OsAsEditor role substrate.
//
// Vision lock: "OS-as-Editor turns Cinema OS from a generator into a
// collaborator. Brother stays the author; the OS proposes and explains.
// Never auto-cuts."
//
// Substrate v1:
//   OsEditorVerdict enum (5 verdicts, append-only).
//   OsEditorProposal: signed proposal carrying verdict + reason-trace
//     + (optional) tighten-delta + OperatorApproved flag + signature.
//   OsEditorProposalSigner: validates structure, refuses tighten with
//     positive delta-ms (would shorten render below contract duration).
//   OsEditorApplier.Apply: requires BOTH OperatorApproved==true AND a
//     valid operator RSA signature line to take effect. Fail-closed.
//
// Sacred D-2 rule: a tighten verdict whose declared `TightenDeltaMs`
//   is negative (would extend) is REJECTED at mint — tightens must
//   only reduce. A tighten that would reduce render below
//   `DeclaredFloorMs` is also REJECTED at mint.
//
// Charter Ns:
//   cinema.editor.proposal
//   cinema.editor.applier

namespace SharedLibrary.Intelligence.OsAsEditor.V1;

public enum OsEditorVerdict
{
    Keep             = 1,
    Tighten          = 2,
    Extend           = 3,
    Reinvent         = 4,
    FlagForBrother   = 5,
}

public sealed record OsEditorProposal(
    string                                          Schema,
    long                                            BeatIndex,
    OsEditorVerdict                                 Verdict,
    int                                             VerdictOrdinal,
    long                                            TightenDeltaMs,
    long                                            DeclaredFloorMs,
    long                                            CurrentDurationMs,
    System.Collections.Generic.IReadOnlyList<string> ReasonTrace,
    bool                                            OperatorApproved,
    string                                          OperatorSignatureHex,
    string                                          ContentIdBlake2bHex,
    string                                          ProposalHashBlake2bHex,
    string                                          SignatureHex)
{
    public const string SchemaTag           = "cinema.editor.proposal.v1";
    public const int    MinReasonTraceCount = 3;
}
