// Bharat Cinema OS · N9 sub-step N9.1 · KaranaVerbCatalogue.
//
// 108-verb id catalogue per AIM §15.BE-6 + TASK_KARANA_VERB_LIBRARY.
// v0 implements the 8 N5/N6-aligned rasa verbs. The other 100 IDs
// are reserved-stub: declared so the manifest schema is stable,
// but `KaranaVerbBaker.Bake` refuses with `verb-not-implemented`.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.Kvl.V1.Library;

public static class KaranaVerbCatalogue
{
    // The 8 N5 canonical rasa-aligned verbs (ordinal-sorted).
    public const string AdbhutaV0    = "karana-adbhuta-v0";
    public const string BhayanakaV0  = "karana-bhayanaka-v0";
    public const string BibhatsaV0   = "karana-bibhatsa-v0";
    public const string HasyaV0      = "karana-hasya-v0";
    public const string KarunaV0     = "karana-karuna-v0";
    public const string RaudraV0     = "karana-raudra-v0";
    public const string ShantaV0     = "karana-shanta-v0";
    public const string ShringaraV0  = "karana-shringara-v0";

    public static readonly IReadOnlyList<string> Implemented = new[]
    {
        AdbhutaV0, BhayanakaV0, BibhatsaV0, HasyaV0,
        KarunaV0, RaudraV0, ShantaV0, ShringaraV0,
    };

    private static readonly IReadOnlyList<string> Reserved = BuildReserved();

    public static readonly IReadOnlyList<string> Catalogue = BuildCatalogue();

    private static IReadOnlyList<string> BuildReserved()
    {
        // 100 reserved-stub IDs: "karana-reserved-001-v0" .. "karana-reserved-100-v0".
        var list = new List<string>(100);
        for (var i = 1; i <= 100; i++)
            list.Add("karana-reserved-" + i.ToString("D3", CultureInfo.InvariantCulture) + "-v0");
        return list;
    }

    private static IReadOnlyList<string> BuildCatalogue()
    {
        var all = new List<string>(108);
        all.AddRange(Implemented);
        all.AddRange(Reserved);
        all.Sort(StringComparer.Ordinal);
        return all;
    }

    public static bool IsInCatalogue(string verbId)
    {
        if (string.IsNullOrEmpty(verbId)) return false;
        // Catalogue is sorted ordinal — binary search.
        var arr = (List<string>)Catalogue;
        var i = arr.BinarySearch(verbId, StringComparer.Ordinal);
        return i >= 0;
    }

    public static bool IsImplemented(string verbId)
    {
        for (var i = 0; i < Implemented.Count; i++)
            if (string.Equals(Implemented[i], verbId, StringComparison.Ordinal))
                return true;
        return false;
    }
}
