// Bharat Cinema OS · N16 sub-step N16.1 · CclVerificationAxes.
//
// v0 catalogue of 5 ordinal-sorted CCL verification axes.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public static class CclVerificationAxes
{
    public const string Attention    = "axis-attention";
    public const string Continuity   = "axis-continuity";
    public const string FeltFidelity = "axis-felt-fidelity";
    public const string Lipsync      = "axis-lipsync";
    public const string NoIllusion   = "axis-no-illusion";
    public const string Rasa         = "axis-rasa";

    /// <summary>
    /// v0 catalogue (5 axes) — preserved for N16 stability.
    /// </summary>
    public static readonly IReadOnlyList<string> Axes = new[]
    {
        Attention, Continuity, Lipsync, NoIllusion, Rasa,
    };

    /// <summary>
    /// v1 catalogue (6 axes, ordinal-sorted) — adds Felt-Fidelity
    /// per AIM §20 Computational Metaphysics Lock Plan. Felt-Fidelity
    /// consumes a LivedState trajectory (Observer/V1/LivedState.cs)
    /// and an AAD intent vector.
    /// </summary>
    public static readonly IReadOnlyList<string> ExtendedAxes = new[]
    {
        Attention, Continuity, FeltFidelity, Lipsync, NoIllusion, Rasa,
    };

    public static bool IsAxis(string axis)
    {
        if (string.IsNullOrEmpty(axis)) return false;
        for (var i = 0; i < ExtendedAxes.Count; i++)
            if (string.Equals(ExtendedAxes[i], axis, StringComparison.Ordinal)) return true;
        return false;
    }

    public static int OrdinalIndex(string axis)
    {
        for (var i = 0; i < ExtendedAxes.Count; i++)
            if (string.Equals(ExtendedAxes[i], axis, StringComparison.Ordinal)) return i;
        return -1;
    }
}
