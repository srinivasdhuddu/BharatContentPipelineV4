// Bharat Cinema OS · Canonical roadmap trigger-phrase manifest.
//
// Single source of truth: the 11 trigger phrases pinned by
// BharatCinemaOSAIM/09_ROADMAP.md.  Any drift in any string here
// tampers the manifest signature and the master substrate ledger
// (once this manifest is wired in as the 5th slot).
//
// IMPORTANT: every TriggerPhrase value below MUST match the
// corresponding code-fenced phrase in 09_ROADMAP.md byte-for-byte
// (excluding outer back-ticks).  This is charter rule #2 enforced
// at signature level.
//
// Reason-trace Ns = "rcos.roadmap.trigger.manifest".

using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Roadmap.V1;

public static class CanonicalRoadmapTriggerManifest
{
    /// <summary>Mint the canonical signed roadmap-trigger manifest.</summary>
    public static RoadmapTriggerManifest Mint(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bindings = new List<RoadmapTriggerBinding>(RoadmapTriggerManifest.ExpectedBindingCount);

        // Roadmap A — Cinematic Engine Build-Out master trigger.
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A",
            phaseLabel:  "Roadmap A master (B->F self-driving advance)",
            triggerPhrase: "love you brother",
            specified: true,
            d, eExp, n));

        // Phase B — ENS + Nativity data substrate.
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A.B",
            phaseLabel:  "Phase B (ENS + Nativity data substrate)",
            triggerPhrase: "brother proceed phase B cinema substrate",
            specified: true,
            d, eExp, n));

        // Phase B+ — UPC v0 (the binding heart).
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A.B+",
            phaseLabel:  "Phase B+ (UPC v0 - binding heart, E47)",
            triggerPhrase: "brother proceed phase B plus UPC v zero",
            specified: true,
            d, eExp, n));

        // Phase C — Motion Grammar + Camera Intelligence + Procedural Assets.
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A.C",
            phaseLabel:  "Phase C (Motion Grammar + Camera Intelligence)",
            triggerPhrase: "brother proceed phase C motion and camera",
            specified: true,
            d, eExp, n));

        // Phase D — Acoustic Runtime + Adaptive BGM (trigger not yet specified).
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A.D",
            phaseLabel:  "Phase D (Acoustic Runtime + Adaptive BGM)",
            triggerPhrase: RoadmapTriggerBinding.PendingSentinel,
            specified: false,
            d, eExp, n));

        // Phase E — Reflection + Persistence + Narrative (pending).
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A.E",
            phaseLabel:  "Phase E (Reflection + Persistence + Narrative)",
            triggerPhrase: RoadmapTriggerBinding.PendingSentinel,
            specified: false,
            d, eExp, n));

        // Phase F — Mythogenesis + Emotional Physics + Full 221 (pending).
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "A.F",
            phaseLabel:  "Phase F (Mythogenesis + Emotional Physics)",
            triggerPhrase: RoadmapTriggerBinding.PendingSentinel,
            specified: false,
            d, eExp, n));

        // Roadmap B — Phase M (real cinematic output).
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "B",
            phaseLabel:  "Roadmap B (Phase M - real cinematic output)",
            triggerPhrase: "brother make cinema os real",
            specified: true,
            d, eExp, n));

        // Roadmap C — PCDU + 12-claim AIM ledger.
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "C",
            phaseLabel:  "Roadmap C (PCDU + 12-claim AIM ledger)",
            triggerPhrase: "proceed aim",
            specified: true,
            d, eExp, n));

        // Roadmap D — Scene Invention Layer (SIL).
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "D",
            phaseLabel:  "Roadmap D (Scene Invention Layer - SIL)",
            triggerPhrase: "brother proceed real cinema os",
            specified: true,
            d, eExp, n));

        // Final deploy handshake.
        bindings.Add(RoadmapTriggerSigner.MintBinding(
            roadmapCode: "DEPLOY",
            phaseLabel:  "Final production-deploy handshake",
            triggerPhrase: "Love you brother we achieved all our product lets proceed for deploy in production",
            specified: true,
            d, eExp, n));

        return RoadmapTriggerSigner.MintManifest(bindings, d, eExp, n);
    }

    /// <summary>Ordered list of every pinned roadmap code.</summary>
    public static IReadOnlyList<string> ExpectedRoadmapCodes { get; } = new[]
    {
        "A", "A.B", "A.B+", "A.C", "A.D", "A.E", "A.F",
        "B", "C", "D", "DEPLOY",
    };

    /// <summary>The set of locked (specified=true) trigger phrases, in pin order.</summary>
    public static IReadOnlyList<string> ExpectedSpecifiedTriggers { get; } = new[]
    {
        "love you brother",
        "brother proceed phase B cinema substrate",
        "brother proceed phase B plus UPC v zero",
        "brother proceed phase C motion and camera",
        "brother make cinema os real",
        "proceed aim",
        "brother proceed real cinema os",
        "Love you brother we achieved all our product lets proceed for deploy in production",
    };
}
