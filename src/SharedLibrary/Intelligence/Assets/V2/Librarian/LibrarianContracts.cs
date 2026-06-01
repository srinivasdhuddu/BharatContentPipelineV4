// AL10 — Asset Library v2 · GlobalLibrarian facade contracts.
//
// Pure data + interfaces.  Sealed records, primary-ctor only.
//
// The librarian is the single seam render dispatchers
// (FirstMovieEeveeXvfbDispatcher, FirstMovieCinematic3DDispatcher,
// future Tier-D/E dispatchers) call to resolve a batch of
// AssetSearchSpec into concrete on-disk asset paths.  AL10
// deliberately STOPS at this seam — actual dispatcher rewiring is
// gated by the operator-WIP boundary (the original-pilot files are not
// touched in Stage 1) and lands in Stage 2.
//
// What every dispatcher MUST do downstream (contract, not yet wired):
//   1. Build an AssetSearchSpec[] for the shot's required assets.
//   2. Call IGlobalLibrarian.ResolveBatch(specs).
//   3. Embed the returned ResolutionTrace verbatim in the render
//      manifest under the assetResolutionTrace[] field.
//   4. Refuse the render if any entry is Blocked / FactoryRefused —
//      no silent fallback to operator-staged paths.
//
// Reason-trace Ns="asset.librarian" echoed in every Reason.

using System;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Librarian;

/// <summary>
/// One row of the per-render <c>assetResolutionTrace[]</c>.
/// Sealed 4-verdict union mirrors <see cref="FindOrGenerate.Outcome"/>
/// but flattens the data the manifest needs:
///   • Resolved   — the dispatcher gets a real <see cref="AssetCandidate"/>
///                  with <see cref="AssetCandidate.RelativePath"/> to load.
///   • Generated  — same as Resolved, plus a <see cref="WasGenerated"/>
///                  flag the operator can audit.
///   • Blocked    — every candidate carried a hard-blocked cue; the
///                  dispatcher MUST refuse the render.
///   • FactoryRefused — generation was needed and the factory said no
///                      (e.g. GPU offline); dispatcher MUST refuse.
/// Every variant carries a <see cref="Reason"/> stamped with the
/// librarian Ns.
/// </summary>
public abstract record ResolutionTraceEntry(AssetSearchSpec Spec, string Reason)
{
    public sealed record Resolved(
        AssetSearchSpec Spec,
        AssetCandidate Candidate,
        int Score,
        int AscendDistance,
        string Reason) : ResolutionTraceEntry(Spec, Reason);

    public sealed record Generated(
        AssetSearchSpec Spec,
        AssetCandidate Candidate,
        bool CreatedNewRow,
        string Reason) : ResolutionTraceEntry(Spec, Reason);

    public sealed record Blocked(
        AssetSearchSpec Spec,
        string Reason) : ResolutionTraceEntry(Spec, Reason);

    public sealed record FactoryRefused(
        AssetSearchSpec Spec,
        string Reason) : ResolutionTraceEntry(Spec, Reason);
}

/// <summary>
/// Output of <see cref="IGlobalLibrarian.ResolveBatch"/>.  Pure data,
/// safe to serialise verbatim into the render manifest.
/// </summary>
/// <param name="Entries">One entry per input spec, same order.</param>
/// <param name="ResolvedCount">Number of <see cref="ResolutionTraceEntry.Resolved"/> entries.</param>
/// <param name="GeneratedCount">Number of <see cref="ResolutionTraceEntry.Generated"/> entries.</param>
/// <param name="BlockedCount">Number of <see cref="ResolutionTraceEntry.Blocked"/> entries.</param>
/// <param name="FactoryRefusedCount">Number of <see cref="ResolutionTraceEntry.FactoryRefused"/> entries.</param>
/// <param name="Reason">Per-batch reason-trace stamped with librarian Ns.</param>
public sealed record ResolutionTrace(
    ImmutableArray<ResolutionTraceEntry> Entries,
    int ResolvedCount,
    int GeneratedCount,
    int BlockedCount,
    int FactoryRefusedCount,
    string Reason)
{
    /// <summary>True iff every entry is Resolved or Generated.  Dispatchers MUST refuse the render otherwise.</summary>
    public bool AllOk => BlockedCount == 0 && FactoryRefusedCount == 0;
}

/// <summary>
/// The single seam render dispatchers call.  Production binds
/// <see cref="GlobalLibrarian"/> against the EF-backed registry +
/// blob store + factory; tests bind it against the in-mem stack.
/// </summary>
public interface IGlobalLibrarian
{
    /// <summary>Resolve a batch of specs into a <see cref="ResolutionTrace"/>.</summary>
    ResolutionTrace ResolveBatch(ImmutableArray<AssetSearchSpec> specs);
}
