// Bharat Cinema OS · N8 sub-step N8.7 · BalLatticeGate.
//
// Single audit signal: "cinema.bal|lattice-violation".
//
// Contract rules:
//   (a) geometry signature verifies.
//   (b) sources  signature verifies.
//   (c) grid     signature verifies.
//   (d) bundle   signature verifies.
//   (e) bundle.GeometryHashBlake2b == geometry.GeometryHashBlake2b.
//   (f) bundle.SourcesHashBlake2b  == sources.SourcesHashBlake2b.
//   (g) bundle.GridHashBlake2b     == grid.GridHashBlake2b.
//   (h) bundle.StepCount           == grid.StepCount.
//   (i) Re-Solve with (geometry, sources, grid, scene, bundle.Seed)
//       reproduces ListenerOutputHashBlake2b AND SampleCount
//       byte-for-byte (G-BAL1).

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Bal.V1.Lattice;

public static class BalLatticeGate
{
    public const string Ns          = "cinema.bal.lattice.gate";
    public const string FamilyNs    = "cinema.bal";
    public const string AuditDetail = "lattice-violation";

    public static void Validate(
        BalGeometry    geometry,
        BalSourceList  sources,
        BalGridParams  grid,
        BalFieldBundle bundle,
        BigInteger     eExp,
        BigInteger     n)
    {
        if (geometry is null || sources is null || grid is null || bundle is null)
            throw new InvalidOperationException(Violation());

        if (!BalGeometrySigner.Verify(geometry, eExp, n))    throw new InvalidOperationException(Violation());
        if (!BalSourceListSigner.Verify(sources, eExp, n))   throw new InvalidOperationException(Violation());
        if (!BalGridParamsSigner.Verify(grid, eExp, n))      throw new InvalidOperationException(Violation());
        if (!BalFieldBundleSigner.Verify(bundle, eExp, n))   throw new InvalidOperationException(Violation());

        if (!string.Equals(bundle.GeometryHashBlake2b, geometry.GeometryHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(bundle.SourcesHashBlake2b, sources.SourcesHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (!string.Equals(bundle.GridHashBlake2b, grid.GridHashBlake2b, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
        if (bundle.StepCount != grid.StepCount)
            throw new InvalidOperationException(Violation());

        // Replay determinism (the heart of G-BAL1).
        BalFieldBundle replayed;
        try
        {
            replayed = BalSolver.Solve(geometry, sources, grid, bundle.SceneNodeId, bundle.Seed);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }
        if (!string.Equals(bundle.ListenerOutputHashBlake2b, replayed.ListenerOutputHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Violation());
        if (bundle.SampleCount != replayed.SampleCount)
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
