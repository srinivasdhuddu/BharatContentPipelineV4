// Bharat Cinema OS · N8 sub-step N8.6 · BalSolver.
//
// Pure-static deterministic 3-D FDTD acoustic wave solver.
//
// Discretisation (2nd-order leapfrog on a uniform grid):
//   p_next[x,y,z] = 2·p[x,y,z] − p_prev[x,y,z]
//                 + C²·(Σ neighbour pressures − 6·p[x,y,z])
//   where C = c·dt/dx (Courant number), enforced ≤ 1/√3 in 3D
//   at BalGridParams.Assemble.
//
// Boundary handling:
//   - Out-of-grid neighbour: clamp to current cell pressure scaled
//     by reflectionGain (Neumann-like reflective wall).
//   - Occupied neighbour: same scaling.
//   - Occupied cell itself stays at 0 (rigid).
//
// Determinism (Charter Rule 4):
//   - Every multiply-add rounded via Math.Round(., 6, ToEven).
//   - Source excitation derived from Blake2b digest only (no RNG).
//   - Listener output canonicalised to int32 LE × 1e6 with [-1,+1]
//     clamp, then Blake2b-256.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bal.V1.Lattice;

public static class BalSolver
{
    public const string Ns = "cinema.bal";

    public static BalFieldBundle Solve(
        BalGeometry   geometry,
        BalSourceList sources,
        BalGridParams grid,
        string        sceneNodeId,
        long          seed)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(grid);
        if (string.IsNullOrEmpty(geometry.GeometryHashBlake2b)) throw new InvalidOperationException(Reason("geometry-unsigned"));
        if (string.IsNullOrEmpty(sources.SourcesHashBlake2b))   throw new InvalidOperationException(Reason("sources-unsigned"));
        if (string.IsNullOrEmpty(grid.GridHashBlake2b))         throw new InvalidOperationException(Reason("grid-unsigned"));
        if (string.IsNullOrWhiteSpace(sceneNodeId))             throw new InvalidOperationException(Reason("scene-node-id-empty"));
        if (geometry.Nx != grid.Nx || geometry.Ny != grid.Ny || geometry.Nz != grid.Nz)
            throw new InvalidOperationException(Reason("geometry-grid-dim-mismatch"));
        if (sources.Nx  != grid.Nx || sources.Ny  != grid.Ny || sources.Nz  != grid.Nz)
            throw new InvalidOperationException(Reason("sources-grid-dim-mismatch"));

        var nx = grid.Nx; var ny = grid.Ny; var nz = grid.Nz;

        // Precompute deterministic scalars.
        var c_mps   = grid.SpeedOfSoundMilliMps / 1000.0;
        var dt_s    = grid.DtMicroSec           / 1_000_000.0;
        var dx_m    = grid.DxMicroMetre         / 1_000_000.0;
        var courant = Math.Round(c_mps * dt_s / dx_m, 6, MidpointRounding.ToEven);
        var c2      = Math.Round(courant * courant, 6, MidpointRounding.ToEven);
        var refl    = Math.Round(grid.ReflectionBp / 10000.0, 6, MidpointRounding.ToEven);

        // Occupancy mask (true = solid).
        var solid = new bool[nx * ny * nz];
        foreach (var cell in BalGeometrySigner.TryParseCells(geometry.OccupancyCsv, nx, ny, nz))
            solid[Idx(cell.X, cell.Y, cell.Z, nx, ny)] = true;

        // Sources + listener cells.
        var srcList = BalSourceListSigner.TryParseSources(sources.SourcesCsv, nx, ny, nz);
        var lstList = BalGridParamsSigner.TryParseListeners(grid.ListenerCellCsv, nx, ny, nz);

        // Working pressure fields (current + previous).
        var pCurr = new double[nx * ny * nz];
        var pPrev = new double[nx * ny * nz];

        // Listener output buffer: SampleCount = StepCount × listenerCount.
        var listenerCount = lstList.Count;
        var sampleCount   = grid.StepCount * listenerCount;
        var samples       = new double[sampleCount];

        // Stable per-source digest seed prefix.
        var prefix = BuildDigestPrefix(geometry.GeometryHashBlake2b, sources.SourcesHashBlake2b, grid.GridHashBlake2b, seed);

        var pNext = new double[nx * ny * nz];

        for (var step = 0; step < grid.StepCount; step++)
        {
            // FDTD step.
            for (var x = 0; x < nx; x++)
            for (var y = 0; y < ny; y++)
            for (var z = 0; z < nz; z++)
            {
                var idx = Idx(x, y, z, nx, ny);
                if (solid[idx]) { pNext[idx] = 0.0; continue; }

                var p0 = pCurr[idx];
                var sumN = Neighbour(x + 1, y, z, p0, solid, pCurr, nx, ny, nz, refl)
                         + Neighbour(x - 1, y, z, p0, solid, pCurr, nx, ny, nz, refl)
                         + Neighbour(x, y + 1, z, p0, solid, pCurr, nx, ny, nz, refl)
                         + Neighbour(x, y - 1, z, p0, solid, pCurr, nx, ny, nz, refl)
                         + Neighbour(x, y, z + 1, p0, solid, pCurr, nx, ny, nz, refl)
                         + Neighbour(x, y, z - 1, p0, solid, pCurr, nx, ny, nz, refl);
                sumN = Math.Round(sumN, 6, MidpointRounding.ToEven);

                var laplacian = Math.Round(sumN - 6.0 * p0, 6, MidpointRounding.ToEven);
                var update    = Math.Round(c2 * laplacian, 6, MidpointRounding.ToEven);
                var twoP      = Math.Round(2.0 * p0, 6, MidpointRounding.ToEven);
                var diff      = Math.Round(twoP - pPrev[idx], 6, MidpointRounding.ToEven);
                pNext[idx]    = Math.Round(diff + update, 6, MidpointRounding.ToEven);
            }

            // Source injection (post-step, into pNext).
            for (var s = 0; s < srcList.Count; s++)
            {
                var src = srcList[s];
                var sIdx = Idx(src.X, src.Y, src.Z, nx, ny);
                if (solid[sIdx]) continue;
                var digest = SourceDigest(prefix, step, s);
                var raw    = Math.Round((digest[step % digest.Length] / 127.5) - 1.0, 6, MidpointRounding.ToEven);
                var gained = Math.Round(raw * (src.GainBp / 10000.0), 6, MidpointRounding.ToEven);
                pNext[sIdx] = Math.Round(pNext[sIdx] + gained, 6, MidpointRounding.ToEven);
            }

            // Listener sampling (from pNext, before the swap).
            for (var l = 0; l < listenerCount; l++)
            {
                var (lx, ly, lz) = lstList[l];
                var v = pNext[Idx(lx, ly, lz, nx, ny)];
                if (v >  1.0) v =  1.0;
                if (v < -1.0) v = -1.0;
                samples[step * listenerCount + l] = Math.Round(v, 6, MidpointRounding.ToEven);
            }

            // Swap: pPrev <- pCurr, pCurr <- pNext, pNext stays alive.
            (pPrev, pCurr, pNext) = (pCurr, pNext, pPrev);
            Array.Clear(pNext);
        }

        // Canonicalise listener output to int32 LE × 1e6.
        var pcmBytes = new byte[sampleCount * sizeof(int)];
        for (var i = 0; i < sampleCount; i++)
        {
            var q = (int)Math.Round(samples[i] * 1_000_000.0, MidpointRounding.ToEven);
            BinaryPrimitives.WriteInt32LittleEndian(pcmBytes.AsSpan(i * sizeof(int), sizeof(int)), q);
        }
        var listenerOutputHash = Convert.ToHexString(Blake2bHash.Hash(pcmBytes, 32).Digest);

        return BalFieldBundleSigner.Assemble(
            sceneNodeId:               sceneNodeId,
            geometryHashBlake2b:       geometry.GeometryHashBlake2b,
            sourcesHashBlake2b:        sources.SourcesHashBlake2b,
            gridHashBlake2b:           grid.GridHashBlake2b,
            seed:                      seed,
            stepCount:                 grid.StepCount,
            sampleCount:               sampleCount,
            listenerOutputHashBlake2b: listenerOutputHash);
    }

    private static int Idx(int x, int y, int z, int nx, int ny) => (z * ny + y) * nx + x;

    private static double Neighbour(
        int x, int y, int z, double pSelf, bool[] solid, double[] pCurr,
        int nx, int ny, int nz, double refl)
    {
        if (x < 0 || x >= nx || y < 0 || y >= ny || z < 0 || z >= nz)
            return Math.Round(pSelf * refl, 6, MidpointRounding.ToEven);
        var idx = Idx(x, y, z, nx, ny);
        if (solid[idx])
            return Math.Round(pSelf * refl, 6, MidpointRounding.ToEven);
        return pCurr[idx];
    }

    private static byte[] BuildDigestPrefix(string geomHash, string srcHash, string gridHash, long seed)
    {
        var seedBE = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(seedBE, seed);
        var list = new List<byte>(geomHash.Length + srcHash.Length + gridHash.Length + 11);
        list.AddRange(Encoding.ASCII.GetBytes(geomHash));
        list.Add(0x00);
        list.AddRange(Encoding.ASCII.GetBytes(srcHash));
        list.Add(0x00);
        list.AddRange(Encoding.ASCII.GetBytes(gridHash));
        list.Add(0x00);
        list.AddRange(seedBE);
        return list.ToArray();
    }

    private static byte[] SourceDigest(byte[] prefix, int step, int srcIdx)
    {
        var input = new byte[prefix.Length + 8];
        Buffer.BlockCopy(prefix, 0, input, 0, prefix.Length);
        BinaryPrimitives.WriteInt32BigEndian(input.AsSpan(prefix.Length, 4),     step);
        BinaryPrimitives.WriteInt32BigEndian(input.AsSpan(prefix.Length + 4, 4), srcIdx);
        return Blake2bHash.Hash(input, 32).Digest;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
