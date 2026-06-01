// Bharat Cinema OS · N7 sub-step N7.1 · WaveguideInstrumentTag.
//
// Tag catalogue for the 6-instrument bank declared in AIM §17 +
// TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md. v0 of this rung only
// implements the physics for `bse-sitar-v0` (Karplus–Strong
// plucked-string). The other 5 tags are intentionally declared
// here so the bundle schema is stable, but produce a refusal
// when handed to Render. They wait for follow-up rungs.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Bse.V1.Waveguide;

public static class WaveguideInstrumentTag
{
    public const string Sitar     = "bse-sitar-v0";
    public const string Bansuri   = "bse-bansuri-v0";
    public const string Veena     = "bse-veena-v0";
    public const string Mridangam = "bse-mridangam-v0";
    public const string Tabla     = "bse-tabla-v0";
    public const string Tanpura   = "bse-tanpura-v0";

    /// <summary>Stable ordinal-sorted catalogue (6 entries).</summary>
    public static readonly IReadOnlyList<string> Catalogue = new[]
    {
        Bansuri, Mridangam, Sitar, Tabla, Tanpura, Veena
    };

    /// <summary>Tags whose Render kernel ships in this rung.</summary>
    public static readonly IReadOnlyList<string> Implemented = new[] { Sitar };

    public static bool IsInCatalogue(string tag)
    {
        for (var i = 0; i < Catalogue.Count; i++)
            if (string.Equals(Catalogue[i], tag, StringComparison.Ordinal))
                return true;
        return false;
    }

    public static bool IsImplemented(string tag)
    {
        for (var i = 0; i < Implemented.Count; i++)
            if (string.Equals(Implemented[i], tag, StringComparison.Ordinal))
                return true;
        return false;
    }
}
