// ALS2-1 — Asset Library v2 Stage-2 · Dispatcher asset resolver seam.
//
// Pure-static helper render dispatchers call to route asset-spec
// resolution through IGlobalLibrarian.  The librarian itself is the
// AL10 seam (asset.librarian); this class stamps every resulting
// reason with the engine-specific dispatcher namespace
// (asset.dispatch.eevee | asset.dispatch.cycles) so the render
// manifest can prove WHICH dispatcher asked for which asset.
//
// Reason-trace Ns="asset.dispatch.<engine>" prepended to every
// entry's Reason and to the per-batch Reason.  No clock, no PRNG,
// no silent fallback — when AllOk=false the helper throws
// AssetResolutionRefusedException carrying the trace verbatim, the
// dispatcher MUST surface this to the operator.

using System;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Librarian;

/// <summary>
/// Engine label used to namespace the resolver's reason-trace.  Mirrors
/// the dispatcher class names without coupling SharedLibrary back to
/// OrchestratorService.
/// </summary>
public enum DispatchEngine
{
    /// <summary>Tier C EEVEE-Next-via-xvfb dispatcher.</summary>
    Eevee = 1,

    /// <summary>Cycles cinematic 3D hero-shot dispatcher.</summary>
    Cycles = 2,
}

/// <summary>
/// Thrown by <see cref="DispatcherAssetResolver.Resolve"/> when the
/// returned <see cref="ResolutionTrace"/> has <see cref="ResolutionTrace.AllOk"/>=false.
/// Carries the trace verbatim so the dispatcher can emit it into the
/// render manifest before failing the render.  Never caught silently.
/// </summary>
public sealed class AssetResolutionRefusedException : Exception
{
    public ResolutionTrace Trace { get; }

    public AssetResolutionRefusedException(string message, ResolutionTrace trace)
        : base(message)
    {
        Trace = trace ?? throw new ArgumentNullException(nameof(trace));
    }
}

/// <summary>
/// Pure-static seam between render dispatchers and the librarian.
/// </summary>
public static class DispatcherAssetResolver
{
    /// <summary>Reason-trace namespace prefix.</summary>
    public const string Ns = "asset.dispatch";

    /// <summary>Engine-specific Ns (eg "asset.dispatch.eevee").</summary>
    public static string EngineNs(DispatchEngine engine) => engine switch
    {
        DispatchEngine.Eevee => $"{Ns}.eevee",
        DispatchEngine.Cycles => $"{Ns}.cycles",
        _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, $"{Ns}: unknown engine."),
    };

    /// <summary>
    /// Resolve <paramref name="specs"/> via the librarian and stamp every
    /// reason with the engine-specific dispatcher Ns.  Returns the
    /// trace unchanged in shape but with prefixed reasons.  Throws
    /// <see cref="AssetResolutionRefusedException"/> when the trace is
    /// not <see cref="ResolutionTrace.AllOk"/>.
    /// </summary>
    /// <param name="engine">Which dispatcher is calling.</param>
    /// <param name="librarian">The AL10 seam (production-bound or in-mem for tests).</param>
    /// <param name="specs">Specs the dispatcher needs resolved.</param>
    /// <param name="beatId">Optional beat identifier to thread into reason for traceability.</param>
    public static ResolutionTrace Resolve(
        DispatchEngine engine,
        IGlobalLibrarian librarian,
        ImmutableArray<AssetSearchSpec> specs,
        string? beatId = null)
    {
        if (librarian is null) throw new ArgumentNullException(nameof(librarian));
        if (specs.IsDefault) throw new ArgumentNullException(nameof(specs));

        var ns = EngineNs(engine);
        var beatTag = string.IsNullOrEmpty(beatId) ? "" : $" beat={beatId}";

        if (specs.Length == 0)
        {
            // Empty batch is a legal no-op — manifest gets an empty trace.
            return new ResolutionTrace(
                Entries: ImmutableArray<ResolutionTraceEntry>.Empty,
                ResolvedCount: 0, GeneratedCount: 0, BlockedCount: 0, FactoryRefusedCount: 0,
                Reason: $"{ns}: empty batch{beatTag} (n=0)");
        }

        var inner = librarian.ResolveBatch(specs);

        // Re-stamp every entry's reason with the dispatcher Ns.  We do
        // NOT mutate verdicts or candidates; only Reason strings so
        // manifest grep contracts hold.  Honest call-out: the inner
        // librarian reason ("asset.librarian: ...") is preserved
        // verbatim after the dispatcher prefix.
        var rewritten = ImmutableArray.CreateBuilder<ResolutionTraceEntry>(inner.Entries.Length);
        foreach (var e in inner.Entries)
        {
            rewritten.Add(e switch
            {
                ResolutionTraceEntry.Resolved r =>
                    new ResolutionTraceEntry.Resolved(r.Spec, r.Candidate, r.Score, r.AscendDistance,
                        $"{ns}:{beatTag} {r.Reason}"),
                ResolutionTraceEntry.Generated g =>
                    new ResolutionTraceEntry.Generated(g.Spec, g.Candidate, g.CreatedNewRow,
                        $"{ns}:{beatTag} {g.Reason}"),
                ResolutionTraceEntry.Blocked b =>
                    new ResolutionTraceEntry.Blocked(b.Spec,
                        $"{ns}:{beatTag} {b.Reason}"),
                ResolutionTraceEntry.FactoryRefused fr =>
                    new ResolutionTraceEntry.FactoryRefused(fr.Spec,
                        $"{ns}:{beatTag} {fr.Reason}"),
                _ => throw new InvalidOperationException(
                    $"{ns}: unknown ResolutionTraceEntry {e.GetType().Name}"),
            });
        }

        var batchReason =
            $"{ns}:{beatTag} {inner.Reason}";

        var stamped = new ResolutionTrace(
            Entries: rewritten.ToImmutable(),
            ResolvedCount: inner.ResolvedCount,
            GeneratedCount: inner.GeneratedCount,
            BlockedCount: inner.BlockedCount,
            FactoryRefusedCount: inner.FactoryRefusedCount,
            Reason: batchReason);

        if (!stamped.AllOk)
        {
            throw new AssetResolutionRefusedException(
                $"{ns}: refusing render — blocked={stamped.BlockedCount}, factoryRefused={stamped.FactoryRefusedCount}{beatTag}.",
                stamped);
        }

        return stamped;
    }

    /// <summary>
    /// Convenience: extract the candidate paths from a trace's Resolved
    /// + Generated entries in input order.  Throws if the trace contains
    /// any Blocked/FactoryRefused entry — call <see cref="Resolve"/>
    /// first which guarantees AllOk on success.
    /// </summary>
    public static ImmutableArray<string> CandidatePaths(ResolutionTrace trace)
    {
        if (trace is null) throw new ArgumentNullException(nameof(trace));
        if (!trace.AllOk)
            throw new InvalidOperationException(
                $"{Ns}: cannot extract paths from a non-AllOk trace ({trace.Reason}).");

        var paths = ImmutableArray.CreateBuilder<string>(trace.Entries.Length);
        foreach (var e in trace.Entries)
        {
            paths.Add(e switch
            {
                ResolutionTraceEntry.Resolved r => r.Candidate.RelativePath,
                ResolutionTraceEntry.Generated g => g.Candidate.RelativePath,
                _ => throw new InvalidOperationException(
                    $"{Ns}: AllOk trace contained {e.GetType().Name} — invariant violated."),
            });
        }
        return paths.ToImmutable();
    }
}
