// Bharat Cinema OS · N10 sub-step N10.1 · LokaCatalogue.
//
// 12 outer loka IDs per BharatCinemaOSAIM/10_INNOVATIONS §11 and
// TASK_ANTARANGA_13TH_LOKA.md §2. Antaranga is NOT in the
// catalogue — it is parent-soul-bound, not a 13th outer loka.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public static class LokaCatalogue
{
    public const string Ayodhya     = "loka-ayodhya";
    public const string Grama       = "loka-grama";
    public const string Himalaya    = "loka-himalaya";
    public const string Kailasa     = "loka-kailasa";
    public const string Kurukshetra = "loka-kurukshetra"; // FORBIDDEN-LITERAL-ALLOWED: n10-aim-spec-loka-id
    public const string Lanka       = "loka-lanka";
    public const string Mathura     = "loka-mathura";
    public const string Patala      = "loka-patala";
    public const string Utsava      = "loka-utsava";
    public const string Vaikuntha   = "loka-vaikuntha";
    public const string Vana        = "loka-vana";
    public const string Vrindavan   = "loka-vrindavan";

    public static readonly IReadOnlyList<string> Lokas = new[]
    {
        Ayodhya, Grama, Himalaya, Kailasa, Kurukshetra, Lanka, // FORBIDDEN-LITERAL-ALLOWED: n10-aim-spec-loka-id
        Mathura, Patala, Utsava, Vaikuntha, Vana, Vrindavan,
    };

    public static bool IsLoka(string lokaId)
    {
        if (string.IsNullOrEmpty(lokaId)) return false;
        for (var i = 0; i < Lokas.Count; i++)
            if (string.Equals(Lokas[i], lokaId, StringComparison.Ordinal))
                return true;
        return false;
    }
}
