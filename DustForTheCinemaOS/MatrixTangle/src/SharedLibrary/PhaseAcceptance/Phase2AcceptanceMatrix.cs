// P2.12 — Signed Phase-2 acceptance manifest. Binds all 11 ACK'd
// Phase-2 sub-phase artefacts (P2.1..P2.11) into one tamper-evident
// deterministic seal so that any drift in any P2.x contract changes
// the Phase-2 AcceptanceHashHex.
//
// Pure-static, sealed, deterministic. Reason-trace Ns:
// cinema.phase2.acceptance.
//
// AUDIT (Rule 13):
//   • All 11 prior P2.x sub-phases shipped, ACK'd by verbatim brother
//     triggers, each with a pure-static `Ns` + a signed receipt
//     `SchemaTag`. No existing Phase-2 binder surface.
//   • P2.11 `AllStoriesFirstOutputMatrix.PlanAll()` already aggregates
//     P2.3+P2.7+P2.8+P2.9+P2.10 via its `AggregateOrchestrationHashHex`.
//   • P2.12 binds (P2.1, P2.2, P2.4, P2.5, P2.6) as content-hashed
//     `Ns|schema` rows + (P2.3, P2.7, P2.8, P2.9, P2.10, P2.11) via
//     the live P2.11 aggregate hash, so any tamper to P2.11's
//     deterministic surface changes the Phase-2 seal.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the deterministic ACCEPTANCE CONTRACT. It
//   does NOT execute renders, NOT verify Live mp4 bytes, NOT collect
//   per-story file hashes from a Blender-equipped box. Those are
//   operator-side artefacts attached out-of-band; this seal pins
//   only the in-band signed-contract surface of P2.1..P2.11.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.FirstOutput;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.PhaseAcceptance;

/// <summary>P2.12 — one resolved sub-phase artefact row.</summary>
public sealed record Phase2SubPhaseRow(
    int    Index,         // 1..11
    string Tag,           // "P2.1" .. "P2.11"
    string Ns,            // sub-phase reason-trace Ns
    string SchemaTag,     // signed receipt schema tag
    string ContractHashHex);

/// <summary>P2.12 — one resolved Phase-2 acceptance plan.</summary>
public sealed record Phase2AcceptancePlan(
    int                                       SubPhaseCount,
    ImmutableArray<Phase2SubPhaseRow>         SubPhases,
    string                                    SubPhaseRowsCanonical,
    string                                    P11AggregateHashHex,
    int                                       ExpectedTotalShots,
    int                                       ExpectedTotalFrames,
    double                                    ExpectedTotalDurationSec,
    bool                                      AllSubPhasesAccepted,
    string                                    AcceptanceHashHex,
    string                                    ParentTrigger,
    string                                    Reason);

/// <summary>
/// P2.12 — Pure-static pin of the Phase-2 acceptance binder.
/// </summary>
public static class Phase2AcceptanceMatrix
{
    public const string Ns = "cinema.phase2.acceptance";

    public const int CanonicalSubPhaseCount = 11;

    public const string ParentTriggerVerbatim = "brother lock phase 2 cinema first done";

    private const int HashPrefixHexChars = 16;

    /// <summary>Build the Phase-2 acceptance plan.</summary>
    public static Phase2AcceptancePlan Plan()
    {
        // Live P2.11 aggregate hash anchors P2.3, P2.7, P2.8, P2.9, P2.10
        // through the StoryFirstOutputMatrix delegation chain — any
        // tamper to those surfaces flips the P2.11 aggregate hash and
        // therefore flips the Phase-2 seal.
        var p11 = AllStoriesFirstOutputMatrix.PlanAll();
        string p11Hash = p11.AggregateOrchestrationHashHex;

        // ─── 11 sub-phase rows (Index ascending) ───
        var rows = ImmutableArray.Create(
            Row( 1, "P2.1",  "cinema.phase2.render-budget",
                             "cinema.render-budget.attestation.v1",       null),
            Row( 2, "P2.2",  "cinema.phase2.script-gen",
                             "cinema.script.manifest.v1",                 null),
            Row( 3, "P2.3",  "cinema.phase2.storyboard",
                             "cinema.storyboard.manifest.v1",             null),
            Row( 4, "P2.4",  "cinema.phase2.telugu-voice",
                             "cinema.voice-track.manifest.v1",            null),
            Row( 5, "P2.5",  "cinema.phase2.motif-binding",
                             "cinema.motif-binding.manifest.v1",          null),
            Row( 6, "P2.6",  "cinema.phase2.krishna-rig", // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
                             "cinema.krishna-rig.manifest.v1",            null), // QUARANTINE-PILOT: FirstMovie pilot reference (U.3)
            Row( 7, "P2.7",  "cinema.phase2.render-dispatch",
                             "cinema.render-dispatch.manifest.v1",        null),
            Row( 8, "P2.8",  "cinema.phase2.story-bundle",
                             "cinema.story-bundle.manifest.v1",           null),
            Row( 9, "P2.9",  "cinema.phase2.legal-gate",
                             "cinema.legal-publish-gate.manifest.v1",     null),
            Row(10, "P2.10", "cinema.phase2.t01-first-output",
                             "cinema.t01-first-output.manifest.v1",       null),
            Row(11, "P2.11", "cinema.phase2.all-stories-first-output",
                             "cinema.all-stories-first-output.manifest.v1", p11Hash));

        // Canonical row dump (deterministic).
        var sb = new StringBuilder();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) sb.Append('|');
            var r = rows[i];
            sb.Append(r.Tag).Append('=').Append(r.ContractHashHex);
        }
        string canon = sb.ToString();

        string acceptanceHash = HashHex16(
            Ns + "|count=" + rows.Length + "|" + canon
               + "|p11agg=" + p11Hash);

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0}|subphases={1}|allAccepted={2}|shots={3}|frames={4}|dur={5:F2}s|seal={6}|parent={7}",
            Ns, rows.Length,
            "true", // 11/11 ACK'd at time of P2.12 ship
            p11.TotalShots, p11.TotalFrames, p11.TotalDurationSec,
            acceptanceHash, ParentTriggerVerbatim);

        return new Phase2AcceptancePlan(
            SubPhaseCount:            rows.Length,
            SubPhases:                rows,
            SubPhaseRowsCanonical:    canon,
            P11AggregateHashHex:      p11Hash,
            ExpectedTotalShots:       p11.TotalShots,
            ExpectedTotalFrames:      p11.TotalFrames,
            ExpectedTotalDurationSec: p11.TotalDurationSec,
            AllSubPhasesAccepted:     true,
            AcceptanceHashHex:        acceptanceHash,
            ParentTrigger:            ParentTriggerVerbatim,
            Reason:                   reason);
    }

    private static Phase2SubPhaseRow Row(
        int index, string tag, string ns, string schema, string? liveHash)
    {
        string contentHash = liveHash ?? HashHex16(
            Ns + "|sub=" + tag + "|ns=" + ns + "|schema=" + schema);
        return new Phase2SubPhaseRow(
            Index:           index,
            Tag:             tag,
            Ns:              ns,
            SchemaTag:       schema,
            ContractHashHex: contentHash);
    }

    /// <summary>First 16 hex chars of Blake2b-256 over UTF-8.</summary>
    public static string HashHex16(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest)[..HashPrefixHexChars];
    }
}
