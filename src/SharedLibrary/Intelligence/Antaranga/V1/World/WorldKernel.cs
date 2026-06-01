// Bharat Cinema OS · N10 sub-step N10.6 · WorldKernel.
//
// PermitEntry: signed-affinity gate for character → loka. Refusal
// is a first-class signed artefact (§13), NOT just a return code.
//
// Two refusal codes:
//   "soul-not-in-affinity-table" — soulId absent from manifest
//   "soul-affinity-zero"          — soulId present with AffinityBp=0

using System;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public static class WorldKernel
{
    public const string Ns = "cinema.antaranga.world";

    public static (bool Allowed, RefusalRecord? Refusal) PermitEntry(
        WorldSoulManifest manifest,
        string            soulId,
        string            requestedAction)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrEmpty(manifest.ManifestHashBlake2b))
            throw new InvalidOperationException(Reason("manifest-unsigned"));
        if (string.IsNullOrWhiteSpace(soulId))
            throw new InvalidOperationException(Reason("soul-id-empty"));
        if (string.IsNullOrWhiteSpace(requestedAction))
            throw new InvalidOperationException(Reason("requested-action-empty"));

        var present = WorldSoulManifestSigner.TryLookupAffinity(
            manifest.SoulAffinityCsv, soulId, out var affinityBp);

        if (!present)
        {
            var refusal = RefusalRecordSigner.Assemble(
                lokaId:          manifest.LokaId,
                soulId:          soulId,
                affinityBp:      0,
                requestedAction: requestedAction,
                refusalReason:   "soul-not-in-affinity-table");
            return (false, refusal);
        }
        if (affinityBp == 0)
        {
            var refusal = RefusalRecordSigner.Assemble(
                lokaId:          manifest.LokaId,
                soulId:          soulId,
                affinityBp:      0,
                requestedAction: requestedAction,
                refusalReason:   "soul-affinity-zero");
            return (false, refusal);
        }
        return (true, null);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
