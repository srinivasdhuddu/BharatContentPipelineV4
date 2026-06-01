// Bharat Cinema OS · Tier 2.14 · Felt-Fidelity score primitive.
//
// Maps a LivedState trajectory + AAD intent (same 7-dim vector) to a
// CCL basis-point score in [0, 10000] suitable for the existing
// CclAxisObservation pipeline. Pure-static, deterministic.
//
// Ns "cinema.ccl.felt-fidelity".

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.Observer.V1;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public static class CclFeltFidelityScore
{
    public const string Ns = "cinema.ccl.felt-fidelity";

    public const int MinBp = 0;
    public const int MaxBp = 10000;

    /// <summary>
    /// Score = 10000 · (1 − meanL1 / ChannelCount), clamped to [0,10000].
    /// 10000 bp = perfect alignment; 0 bp = maximum divergence.
    /// </summary>
    public static int Score(IReadOnlyList<LivedState> trajectory, LivedState intent)
    {
        ArgumentNullException.ThrowIfNull(trajectory);
        ArgumentNullException.ThrowIfNull(intent);
        if (trajectory.Count == 0)
            throw new InvalidOperationException(Reason("trajectory-empty"));
        if (!intent.InRange())
            throw new InvalidOperationException(Reason("intent-out-of-range"));

        var intentArr = intent.AsArray();
        double sumL1  = 0;
        foreach (var state in trajectory)
        {
            if (state is null)
                throw new InvalidOperationException(Reason("trajectory-null-entry"));
            if (!state.InRange())
                throw new InvalidOperationException(Reason("trajectory-state-out-of-range"));
            var arr = state.AsArray();
            double frameL1 = 0;
            for (var i = 0; i < LivedState.ChannelCount; i++)
                frameL1 += Math.Abs(arr[i] - intentArr[i]);
            sumL1 += frameL1;
        }

        var meanL1   = sumL1 / trajectory.Count;
        var fidelity = 1.0 - (meanL1 / LivedState.ChannelCount);
        if (fidelity < 0) fidelity = 0;
        if (fidelity > 1) fidelity = 1;
        var bp = (int)Math.Round(fidelity * MaxBp, MidpointRounding.AwayFromZero);
        if (bp < MinBp) bp = MinBp;
        if (bp > MaxBp) bp = MaxBp;
        return bp;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
