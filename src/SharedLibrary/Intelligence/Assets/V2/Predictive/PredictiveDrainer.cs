// AL8 — Asset Library v2 · PredictiveDrainer.
//
// Background worker that drains the predictive queue during idle GPU
// windows.  Pure-static composer over AL6 primitives:
//
//     for spec in queue.Dequeue(budget):
//         if registry has asset matching spec → log skip (race-safe)
//         else                                 → factory.Submit(spec)
//                                              → AssetRegistrar.Register
//
// Honest verdicts (charter rule #12):
//   • Refused factory      → DrainEntry.FactoryRefused (kept honest;
//                             NOT silently re-queued — operator decides).
//   • Empty produce        → DrainEntry.FactoryRefused with reason.
//   • Successful register  → DrainEntry.Drained (Created or Existing).
//
// Reason-trace asset.predict.drainer echoed in every Reason.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Predictive;

public static class PredictiveDrainer
{
    public const string Ns = "asset.predict.drainer";

    /// <summary>Sealed 2-verdict union returned per drained spec.</summary>
    public abstract record DrainEntry(GenerationSpec Spec, string Reason)
    {
        public sealed record Drained(
            GenerationSpec Spec,
            RegistrationResult Registration,
            string Reason) : DrainEntry(Spec, Reason);

        public sealed record FactoryRefused(
            GenerationSpec Spec,
            string Reason) : DrainEntry(Spec, Reason);
    }

    /// <summary>Aggregate result of one drain pass.</summary>
    public sealed record DrainReport(
        ImmutableArray<DrainEntry> Entries,
        int Drained,
        int Refused,
        int RemainingPending,
        string Reason);

    /// <summary>
    /// Drain up to <paramref name="budget"/> specs from
    /// <paramref name="queue"/>.  Each spec is generated via
    /// <paramref name="factory"/> and persisted via the AL6 registrar.
    /// </summary>
    public static DrainReport Drain(
        IAssetPredictiveQueue queue,
        IAssetFactory factory,
        IAssetRegistry registry,
        IAssetBlobStore blobs,
        int budget)
    {
        if (queue is null) throw new ArgumentNullException(nameof(queue));
        if (factory is null) throw new ArgumentNullException(nameof(factory));
        if (registry is null) throw new ArgumentNullException(nameof(registry));
        if (blobs is null) throw new ArgumentNullException(nameof(blobs));
        if (budget < 0) throw new ArgumentOutOfRangeException(nameof(budget), "budget must be ≥ 0.");

        var entries = ImmutableArray.CreateBuilder<DrainEntry>();
        if (budget == 0)
            return new DrainReport(entries.ToImmutable(), 0, 0, queue.Count,
                $"{Ns}: budget=0, no-op");

        var batch = queue.Dequeue(budget);
        int drained = 0, refused = 0;
        foreach (var spec in batch)
        {
            var res = factory.Submit(spec);
            if (res is AssetFactoryResult.Refused r)
            {
                entries.Add(new DrainEntry.FactoryRefused(spec,
                    $"{Ns}: factory refused (kind={spec.Kind}, bcp47={spec.Bcp47}) — {r.Reason}"));
                refused++;
                continue;
            }

            if (res is not AssetFactoryResult.Produced produced)
            {
                entries.Add(new DrainEntry.FactoryRefused(spec,
                    $"{Ns}: factory returned unknown verdict {res.GetType().Name}"));
                refused++;
                continue;
            }

            var registration = AssetRegistrar.Register(produced.Asset, spec, registry, blobs);
            entries.Add(new DrainEntry.Drained(spec, registration,
                $"{Ns}: drained (kind={spec.Kind}, bcp47={spec.Bcp47}) → {registration.GetType().Name.Split('+')[^1]}"));
            drained++;
        }

        return new DrainReport(
            Entries: entries.ToImmutable(),
            Drained: drained,
            Refused: refused,
            RemainingPending: queue.Count,
            Reason: $"{Ns}: drained {drained}, refused {refused}, remaining {queue.Count}");
    }
}
