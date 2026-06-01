// BCOS-D7 — RealParallax2_5D lip-sync policy (Tier-B capability gate).
//
// Pure-static decision: given a shot's narration/character/client-health
// signals, decide whether the RealParallax2_5DEngine should APPLY lip-sync,
// SKIP it (input incomplete by design), or REFUSE it (a dependency the
// shot expected to use is unhealthy — fail loudly, never silently false-flag).
//
// Sits between the Five-Tier Epic tier matrix
// (ShotTierContract.IsLipSyncCapable(B_Parallax25D) = true) and the runtime
// engine (RealParallax2_5DEngine), so the engine carries no decision logic
// of its own — it only obeys the policy verdict and writes the receipt.
//
// Reason namespace: "VL.cog.dir.lipsync.realparallax".
// Charter: sealed records, primary-ctor only, no body validators,
//          pure-static dispatch, InvariantCulture for any formatting.

using System.Globalization;

namespace SharedLibrary.Director;

/// <summary>Verdict on whether a Tier-B shot should run lip-sync.</summary>
public enum LipSyncDecision
{
    /// <summary>Skip silently — by-design absence of voice/character; not a failure.</summary>
    Skip = 0,
    /// <summary>Apply lip-sync — emit phoneme/viseme sidecar via ILipSyncClient.</summary>
    Apply = 1,
    /// <summary>Refuse loudly — a dependency the shot expected is unhealthy.</summary>
    Refuse = 2,
}

/// <summary>Inputs the policy considers when deciding.</summary>
public sealed record LipSyncPolicyInput(
    bool VoicePresent,
    bool CharacterPresent,
    bool LipSyncClientHealthy,
    string ShotId);

/// <summary>Policy outcome carrying decision and Reason trace (Ns prefix).</summary>
public sealed record LipSyncPolicyOutcome(
    LipSyncDecision Decision,
    string Reason);

/// <summary>Pure-static Tier-B lip-sync policy.</summary>
public static class RealParallaxLipSyncPolicy
{
    private const string Ns = "VL.cog.dir.lipsync.realparallax";

    /// <summary>Decide whether lip-sync should run for one Tier-B shot.</summary>
    public static LipSyncPolicyOutcome Decide(LipSyncPolicyInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var shot = input.ShotId ?? string.Empty;

        // SKIP branches — by-design absences. Not failures.
        if (!input.VoicePresent)
            return new LipSyncPolicyOutcome(
                LipSyncDecision.Skip,
                string.Format(CultureInfo.InvariantCulture,
                    "{0}|skip:no-voice:{1}", Ns, shot));

        if (!input.CharacterPresent)
            return new LipSyncPolicyOutcome(
                LipSyncDecision.Skip,
                string.Format(CultureInfo.InvariantCulture,
                    "{0}|skip:no-character:{1}", Ns, shot));

        // REFUSE branch — caller expected lip-sync but the sidecar is down.
        // Never silently false-flag SupportsLipSync; tell the caller to halt.
        if (!input.LipSyncClientHealthy)
            return new LipSyncPolicyOutcome(
                LipSyncDecision.Refuse,
                string.Format(CultureInfo.InvariantCulture,
                    "{0}|refuse:client-unhealthy:{1}", Ns, shot));

        // APPLY — voice + character + healthy client = emit visemes sidecar.
        return new LipSyncPolicyOutcome(
            LipSyncDecision.Apply,
            string.Format(CultureInfo.InvariantCulture,
                "{0}|apply:visemes-sidecar:{1}", Ns, shot));
    }
}
