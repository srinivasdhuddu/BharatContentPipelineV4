using System.Collections.Generic;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Performance;

/// <summary>
/// BNOS Layer 6 — Performance Compiler.
///
/// <para>
/// Compiles a list of <see cref="Beat"/>s + a <see cref="StyleProfile"/> into a
/// list of <see cref="Shot"/>s. One shot per beat for now (multi-shot beats are
/// reserved for a future commit; the <c>Shot.OrderInBeat</c> field is already
/// in place for that).
/// </para>
/// <para>
/// Implementations MUST be pure: no I/O, no clock, deterministic given the same
/// beats and style profile.
/// </para>
/// </summary>
public interface IPerformanceCompiler
{
    /// <summary>
    /// Compile the given beat list into shots using the supplied style profile.
    /// </summary>
    /// <param name="beats">Source beats. Order is preserved.</param>
    /// <param name="styleProfile">Style profile whose rules drive emotion → shot mapping.</param>
    /// <returns>One shot per beat, in input order, deterministic.</returns>
    IReadOnlyList<Shot> Compile(IReadOnlyList<Beat> beats, StyleProfile styleProfile);
}
