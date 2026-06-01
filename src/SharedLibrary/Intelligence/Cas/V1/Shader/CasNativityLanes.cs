// Bharat Cinema OS · N13 sub-step N13.1 · CasNativityLanes.
//
// v0 catalogue of 5 ordinal-sorted nativity lanes accepted by CAS.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Cas.V1.Shader;

public static class CasNativityLanes
{
    public const string Classical = "lane-classical";
    public const string Grama     = "lane-grama";
    public const string Lanka     = "lane-lanka";
    public const string Mathura   = "lane-mathura";
    public const string Vrindavan = "lane-vrindavan";

    public static readonly IReadOnlyList<string> Lanes = new[]
    {
        Classical, Grama, Lanka, Mathura, Vrindavan,
    };

    public static bool IsLane(string lane)
    {
        if (string.IsNullOrEmpty(lane)) return false;
        for (var i = 0; i < Lanes.Count; i++)
            if (string.Equals(Lanes[i], lane, StringComparison.Ordinal))
                return true;
        return false;
    }
}
