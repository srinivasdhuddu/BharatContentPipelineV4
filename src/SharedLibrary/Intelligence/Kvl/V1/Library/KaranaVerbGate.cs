// Bharat Cinema OS · N9 sub-step N9.7 · KaranaVerbGate.
//
// Single audit signal: "cinema.kvl|verb-violation".
//
// Contract rules:
//   (a) manifest signature verifies.
//   (b) proportions signature verifies.
//   (c) bundle signature verifies.
//   (d) bundle.ManifestHash    == manifest.ManifestHashBlake2b.
//   (e) bundle.ProportionsHash == proportions.ProportionsHashBlake2b.
//   (f) bundle.VerbId is in manifest AND is permitted on character.
//   (g) intensity + duration within the template's ranges.
//   (h) re-Bake reproduces PoseTrackHashBlake2b AND PoseSampleCount
//       byte-for-byte (G-KVL1).
//   (i) bundle.StepCount == ceil(DurationMilli * PoseHz / 1000).

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Kvl.V1.Library;

public static class KaranaVerbGate
{
    public const string Ns          = "cinema.kvl.verb.gate";
    public const string FamilyNs    = "cinema.kvl";
    public const string AuditDetail = "verb-violation";

    public static void Validate(
        KaranaVerbManifest   manifest,
        CharacterProportions proportions,
        PoseTrackBundle      bundle,
        BigInteger           eExp,
        BigInteger           n)
    {
        if (manifest is null || proportions is null || bundle is null)
            throw new InvalidOperationException(Violation());

        if (!KaranaVerbManifestSigner.Verify(manifest, eExp, n))     throw new InvalidOperationException(Violation());
        if (!CharacterProportionsSigner.Verify(proportions, eExp, n)) throw new InvalidOperationException(Violation());
        if (!PoseTrackBundleSigner.Verify(bundle, eExp, n))           throw new InvalidOperationException(Violation());

        if (!string.Equals(bundle.ManifestHashBlake2b, manifest.ManifestHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(bundle.ProportionsHashBlake2b, proportions.ProportionsHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());

        // Lookup template + permitted check.
        KaranaVerbTemplate? template = null;
        foreach (var t in KaranaVerbManifestSigner.TryParseTemplates(manifest.TemplatesCsv))
            if (string.Equals(t.VerbId, bundle.VerbId, StringComparison.Ordinal)) { template = t; break; }
        if (template is null) throw new InvalidOperationException(Violation());
        if (!CharacterProportionsSigner.IsPermitted(proportions, bundle.VerbId))
            throw new InvalidOperationException(Violation());

        if (bundle.IntensityBp   < template.IntensityMinBp   || bundle.IntensityBp   > template.IntensityMaxBp)
            throw new InvalidOperationException(Violation());
        if (bundle.DurationMilli < template.DurationMinMilli || bundle.DurationMilli > template.DurationMaxMilli)
            throw new InvalidOperationException(Violation());

        var expectedStep = (int)(((long)bundle.DurationMilli * KaranaVerbBaker.PoseHz + 999) / 1000);
        if (bundle.StepCount != expectedStep)
            throw new InvalidOperationException(Violation());

        // Replay determinism (the heart of G-KVL1).
        PoseTrackBundle replayed;
        try
        {
            replayed = KaranaVerbBaker.Bake(
                manifest, proportions, bundle.VerbId,
                bundle.IntensityBp, bundle.DurationMilli,
                bundle.SceneNodeId, bundle.Seed);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }
        if (!string.Equals(bundle.PoseTrackHashBlake2b, replayed.PoseTrackHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (bundle.PoseSampleCount != replayed.PoseSampleCount)
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
