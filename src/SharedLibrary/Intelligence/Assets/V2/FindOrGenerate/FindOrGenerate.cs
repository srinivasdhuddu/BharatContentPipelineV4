// AL6 — Asset Library v2 · FindOrGenerate orchestrator.
//
// Closes the loop:
//   Search → if Hit/DegradedHit/HardBlocked → return as-is.
//          → if GenerationRequired       → IAssetFactory.Submit(spec)
//                                        → AssetRegistrar.Register(...)
//                                        → re-build source, re-search,
//                                          which now MUST return Hit.
//
// Reason-trace Ns="asset.findorgen".  Pure-static · stateless · no
// silent fallback (a Refused factory short-circuits to a verdict that
// names the refusal — caller must surface this to the operator).

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;

public static class FindOrGenerate
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.findorgen";

    /// <summary>Sealed 3-verdict union returned from <see cref="Run"/>.</summary>
    public abstract record Outcome(string Reason)
    {
        /// <summary>Search returned a Hit/DegradedHit directly — no generation needed.</summary>
        public sealed record Found(AssetSearchVerdict Verdict, string Reason) : Outcome(Reason);

        /// <summary>
        /// Search returned GenerationRequired; factory produced bytes; registrar
        /// persisted; re-search returned a Hit/DegradedHit.  <see cref="Registration"/>
        /// distinguishes Created vs Existing (idempotent re-submit).
        /// </summary>
        public sealed record Generated(
            AssetSearchVerdict Verdict,
            RegistrationResult Registration,
            string Reason) : Outcome(Reason);

        /// <summary>
        /// Either the factory refused or the original Search returned HardBlocked
        /// (which is an explicit "do not generate" signal — every candidate
        /// carried a hard-blocked cue).  Caller must surface, never silently
        /// fall back.
        /// </summary>
        public sealed record Blocked(AssetSearchVerdict Verdict, string Reason) : Outcome(Reason);

        /// <summary>
        /// The factory was Produced AND the registrar wrote a row, but the
        /// post-generation re-search still failed to surface a Hit.  This is
        /// a programmer error in the registrar/source plumbing — never
        /// silenced.
        /// </summary>
        public sealed record FactoryRefused(string Reason) : Outcome(Reason);
    }

    /// <summary>
    /// Run the full Find-or-Generate loop.  <paramref name="rebuildSource"/>
    /// is a callback that re-materialises an <see cref="IAssetCandidateSource"/>
    /// from the registry's current snapshot.  Tests pass a one-liner;
    /// production wires the EF-backed source factory.
    /// </summary>
    public static Outcome Run(
        AssetSearchSpec spec,
        IAssetCandidateSource source,
        IAssetFactory factory,
        IAssetRegistry registry,
        IAssetBlobStore blobs,
        Func<IAssetRegistry, IAssetCandidateSource> rebuildSource)
    {
        if (spec is null) throw new ArgumentNullException(nameof(spec));
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (factory is null) throw new ArgumentNullException(nameof(factory));
        if (registry is null) throw new ArgumentNullException(nameof(registry));
        if (blobs is null) throw new ArgumentNullException(nameof(blobs));
        if (rebuildSource is null) throw new ArgumentNullException(nameof(rebuildSource));

        var first = AssetSearcher.Search(source, spec);
        switch (first)
        {
            case AssetSearchVerdict.Hit:
            case AssetSearchVerdict.DegradedHit:
                return new Outcome.Found(first, $"{Ns}: search hit on first pass");
            case AssetSearchVerdict.HardBlocked hb:
                return new Outcome.Blocked(hb,
                    $"{Ns}: search hard-blocked ({hb.BlockedAssetIds.Count} candidates) — generation refused by policy");
            case AssetSearchVerdict.GenerationRequired gr:
            {
                var produce = factory.Submit(gr.Spec);
                if (produce is AssetFactoryResult.Refused refused)
                    return new Outcome.FactoryRefused($"{Ns}: factory refused — {refused.Reason}");

                if (produce is not AssetFactoryResult.Produced produced)
                    return new Outcome.FactoryRefused($"{Ns}: factory returned unknown verdict {produce.GetType().Name}");

                var registration = AssetRegistrar.Register(produced.Asset, gr.Spec, registry, blobs);

                // Re-build source from the registry snapshot and re-search.
                var refreshed = rebuildSource(registry);
                var second = AssetSearcher.Search(refreshed, spec);
                if (second is AssetSearchVerdict.Hit or AssetSearchVerdict.DegradedHit)
                {
                    return new Outcome.Generated(
                        Verdict: second,
                        Registration: registration,
                        Reason: $"{Ns}: generated + re-searched → {second.GetType().Name.Split('+')[^1]}");
                }

                return new Outcome.FactoryRefused(
                    $"{Ns}: generated bytes but re-search returned {second.GetType().Name.Split('+')[^1]} — registrar/source plumbing bug");
            }
            default:
                return new Outcome.FactoryRefused($"{Ns}: unknown search verdict {first.GetType().Name}");
        }
    }
}
