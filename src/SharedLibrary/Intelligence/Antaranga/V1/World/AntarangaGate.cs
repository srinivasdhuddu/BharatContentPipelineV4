// Bharat Cinema OS · N10 sub-step N10.8 · AntarangaGate.
//
// Single family audit signal: "cinema.antaranga|world-violation".
//
// Validate(resonance, scene): scene-replay determinism.
// ValidateRefusal(manifest, refusal): refusal-ledger binding.

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public static class AntarangaGate
{
    public const string Ns          = "cinema.antaranga.gate";
    public const string FamilyNs    = "cinema.antaranga";
    public const string AuditDetail = "world-violation";

    public static void Validate(
        ResonanceState resonance,
        AntarangaScene scene,
        BigInteger     eExp,
        BigInteger     n)
    {
        if (resonance is null || scene is null)
            throw new InvalidOperationException(Violation());

        if (!ResonanceStateSigner.Verify(resonance, eExp, n)) throw new InvalidOperationException(Violation());
        if (!AntarangaSceneSigner.Verify(scene, eExp, n))     throw new InvalidOperationException(Violation());

        if (!string.Equals(scene.ResonanceHashBlake2b, resonance.StateHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(scene.ParentSoulRef, resonance.SoulId, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (scene.StepCount != AntarangaGenerator.StepCount)
            throw new InvalidOperationException(Violation());

        AntarangaScene replayed;
        try
        {
            replayed = AntarangaGenerator.Derive(resonance, scene.NativityLane, scene.Seed);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }

        if (!string.Equals(scene.GeometryGeneratorHashBlake2b, replayed.GeometryGeneratorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(scene.LightingMotifCsv, replayed.LightingMotifCsv, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (scene.EntityCount != replayed.EntityCount)
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(
        WorldSoulManifest manifest,
        RefusalRecord     refusal,
        BigInteger        eExp,
        BigInteger        n)
    {
        if (manifest is null || refusal is null)
            throw new InvalidOperationException(Violation());

        if (!WorldSoulManifestSigner.Verify(manifest, eExp, n)) throw new InvalidOperationException(Violation());
        if (!RefusalRecordSigner.Verify(refusal, eExp, n))      throw new InvalidOperationException(Violation());

        if (!string.Equals(refusal.LokaId, manifest.LokaId, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());

        var present = WorldSoulManifestSigner.TryLookupAffinity(
            manifest.SoulAffinityCsv, refusal.SoulId, out var affinityBp);

        // Refusal is legitimate iff soul absent OR affinity is zero,
        // AND the affinity stamped on the refusal record agrees with
        // what the manifest actually says.
        if (present)
        {
            if (affinityBp != 0)                       throw new InvalidOperationException(Violation());
            if (refusal.AffinityBp != affinityBp)      throw new InvalidOperationException(Violation());
            if (!string.Equals(refusal.RefusalReason, "soul-affinity-zero", StringComparison.Ordinal))
                throw new InvalidOperationException(Violation());
        }
        else
        {
            if (refusal.AffinityBp != 0)               throw new InvalidOperationException(Violation());
            if (!string.Equals(refusal.RefusalReason, "soul-not-in-affinity-table", StringComparison.Ordinal))
                throw new InvalidOperationException(Violation());
        }
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
