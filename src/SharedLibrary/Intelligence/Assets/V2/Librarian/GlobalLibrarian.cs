// AL10 — Asset Library v2 · GlobalLibrarian.
//
// Sealed primary-ctor class.  Wraps the AL2 AssetSearcher + AL6
// FindOrGenerate orchestrator + AL6 IAssetRegistry/IAssetBlobStore /
// IAssetFactory into the single seam render dispatchers call.
//
// Reason-trace Ns="asset.librarian" echoed on every entry + the
// per-batch reason.  Pure: deterministic given (registry, factory,
// blobs) state.  No clock.  No PRNG.  No silent fallback — Blocked /
// FactoryRefused entries propagate unchanged into ResolutionTrace.

using System;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Search;
using FindOrGen = SharedLibrary.Intelligence.Assets.V2.FindOrGenerate.FindOrGenerate;

namespace SharedLibrary.Intelligence.Assets.V2.Librarian;

/// <summary>
/// Resolves a batch of <see cref="AssetSearchSpec"/> into a
/// <see cref="ResolutionTrace"/> by composing
/// <see cref="FindOrGenerate"/> per spec.  Sealed primary-ctor.
/// </summary>
public sealed class GlobalLibrarian(
    IAssetCandidateSource source,
    IAssetFactory factory,
    IAssetRegistry registry,
    IAssetBlobStore blobs,
    Func<IAssetRegistry, IAssetCandidateSource> rebuildSource)
    : IGlobalLibrarian
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.librarian";

    private readonly IAssetCandidateSource _source = source ?? throw new ArgumentNullException(nameof(source));
    private readonly IAssetFactory _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    private readonly IAssetRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly IAssetBlobStore _blobs = blobs ?? throw new ArgumentNullException(nameof(blobs));
    private readonly Func<IAssetRegistry, IAssetCandidateSource> _rebuildSource =
        rebuildSource ?? throw new ArgumentNullException(nameof(rebuildSource));

    public ResolutionTrace ResolveBatch(ImmutableArray<AssetSearchSpec> specs)
    {
        if (specs.IsDefault)
            throw new ArgumentNullException(nameof(specs));

        var entries = ImmutableArray.CreateBuilder<ResolutionTraceEntry>(specs.Length);
        var resolved = 0;
        var generated = 0;
        var blocked = 0;
        var refused = 0;

        // Re-build source between iterations so a freshly-generated
        // candidate is visible to the next spec's Search (deterministic
        // intra-batch ordering matters for fixtures).
        var workingSource = _source;

        foreach (var spec in specs)
        {
            var outcome = FindOrGen.Run(spec, workingSource, _factory, _registry, _blobs, _rebuildSource);
            ResolutionTraceEntry entry = outcome switch
            {
                FindOrGen.Outcome.Found f when f.Verdict is AssetSearchVerdict.Hit hit =>
                    new ResolutionTraceEntry.Resolved(spec, hit.Candidate, hit.Score,
                        AscendDistance: 0,
                        Reason: $"{Ns}: resolved Hit (score={hit.Score}, name={hit.Candidate.Name})"),

                FindOrGen.Outcome.Found f when f.Verdict is AssetSearchVerdict.DegradedHit dh =>
                    new ResolutionTraceEntry.Resolved(spec, dh.Candidate, dh.Score,
                        AscendDistance: dh.AscendDistance,
                        Reason: $"{Ns}: resolved DegradedHit (score={dh.Score}, ascend={dh.AscendDistance}, name={dh.Candidate.Name})"),

                FindOrGen.Outcome.Generated g when g.Verdict is AssetSearchVerdict.Hit ghit =>
                    new ResolutionTraceEntry.Generated(spec, ghit.Candidate,
                        CreatedNewRow: g.Registration is RegistrationResult.Created,
                        Reason: $"{Ns}: generated → Hit (score={ghit.Score}, name={ghit.Candidate.Name}, created={g.Registration is RegistrationResult.Created})"),

                FindOrGen.Outcome.Generated g when g.Verdict is AssetSearchVerdict.DegradedHit gdh =>
                    new ResolutionTraceEntry.Generated(spec, gdh.Candidate,
                        CreatedNewRow: g.Registration is RegistrationResult.Created,
                        Reason: $"{Ns}: generated → DegradedHit (score={gdh.Score}, ascend={gdh.AscendDistance}, name={gdh.Candidate.Name})"),

                FindOrGen.Outcome.Blocked b =>
                    new ResolutionTraceEntry.Blocked(spec,
                        Reason: $"{Ns}: blocked ({b.Reason})"),

                FindOrGen.Outcome.FactoryRefused fr =>
                    new ResolutionTraceEntry.FactoryRefused(spec,
                        Reason: $"{Ns}: factory refused ({fr.Reason})"),

                _ => throw new InvalidOperationException(
                    $"{Ns}: unknown FindOrGenerate.Outcome {outcome.GetType().Name}"),
            };

            switch (entry)
            {
                case ResolutionTraceEntry.Resolved: resolved++; break;
                case ResolutionTraceEntry.Generated: generated++; break;
                case ResolutionTraceEntry.Blocked: blocked++; break;
                case ResolutionTraceEntry.FactoryRefused: refused++; break;
            }
            entries.Add(entry);

            // Refresh the working source so subsequent specs see the
            // newly-registered candidate (matters for batches that ask
            // for the same Kind/Bcp47 twice).
            if (entry is ResolutionTraceEntry.Generated)
                workingSource = _rebuildSource(_registry);
        }

        var batchReason =
            $"{Ns}: batch resolved (n={specs.Length}, resolved={resolved}, generated={generated}, " +
            $"blocked={blocked}, factoryRefused={refused})";

        return new ResolutionTrace(
            Entries: entries.ToImmutable(),
            ResolvedCount: resolved,
            GeneratedCount: generated,
            BlockedCount: blocked,
            FactoryRefusedCount: refused,
            Reason: batchReason);
    }
}
