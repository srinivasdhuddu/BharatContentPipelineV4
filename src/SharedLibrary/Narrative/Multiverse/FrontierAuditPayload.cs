using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>
/// BNOS Post-G5 — serialises a <see cref="ParetoSelector.Selection"/> + the
/// full scored candidate list into a compact, single-line JSON payload that
/// is safe to stuff into <c>NarrativeMutationAudit.DiagnosticMessage</c>.
///
/// <para>
/// Schema (versioned via the <c>v</c> field — bump on any breaking change):
/// <code>
/// {"v":1,"winner":"inject_conflict","weighted":0.732,
///  "frontier":[{"m":"inject_conflict","s":[a,i,m,n,c],"w":0.732}, ...],
///  "dropped":["adjust_duration", ...]}
/// </code>
/// </para>
/// <para>
/// Pure / no IO. Round-trippable via <see cref="TryParse"/>.
/// </para>
/// </summary>
public static class FrontierAuditPayload
{
    public const string Prefix = "frontier:v1";
    public const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions _opts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
    };

    /// <summary>
    /// Returns a single line of the form
    /// <c>"{Prefix} {json} :: {humanDescription}"</c>. The human-readable
    /// suffix is preserved so existing log filters keep working.
    /// </summary>
    public static string Encode(
        IReadOnlyList<(GraphVariant Variant, MultiObjectiveScore Score)> scored,
        ParetoSelector.Selection selection,
        string humanDescription)
    {
        ArgumentNullException.ThrowIfNull(scored);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(humanDescription);

        var frontierLabels = new HashSet<string>(
            selection.Frontier.Select(f => f.MutatorLabel),
            StringComparer.Ordinal);

        var frontier = scored
            .Where(c => frontierLabels.Contains(c.Variant.MutatorLabel))
            .Select(c => new FrontierItem(
                m: c.Variant.MutatorLabel,
                s: new[]
                {
                    Round(c.Score.AudienceFit),
                    Round(c.Score.IntentFit),
                    Round(c.Score.MemoryClosure),
                    Round(c.Score.NarrativeConsistency),
                    Round(c.Score.CharacterArcCompleteness),
                },
                w: Round(c.Score.Weighted(MultiObjectiveWeights.Default))))
            .ToList();

        var dropped = scored
            .Where(c => !frontierLabels.Contains(c.Variant.MutatorLabel))
            .Select(c => c.Variant.MutatorLabel)
            .ToList();

        var payload = new AuditPayload(
            v: SchemaVersion,
            winner: selection.Variant.MutatorLabel,
            weighted: Round(selection.WeightedScore),
            frontier: frontier,
            dropped: dropped);

        var json = JsonSerializer.Serialize(payload, _opts);
        return $"{Prefix} {json} :: {humanDescription}";
    }

    /// <summary>
    /// Tries to parse a previously encoded payload. Returns false on any
    /// shape mismatch (missing prefix, malformed JSON, version mismatch).
    /// </summary>
    public static bool TryParse(string? raw, out AuditPayload? payload, out string humanDescription)
    {
        payload = null;
        humanDescription = string.Empty;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        if (!raw.StartsWith(Prefix, StringComparison.Ordinal)) return false;

        var afterPrefix = raw.AsSpan(Prefix.Length).TrimStart();
        var sep = afterPrefix.IndexOf(" :: ", StringComparison.Ordinal);
        ReadOnlySpan<char> jsonSpan;
        if (sep < 0)
        {
            jsonSpan = afterPrefix;
        }
        else
        {
            jsonSpan = afterPrefix[..sep];
            humanDescription = afterPrefix[(sep + 4)..].ToString();
        }

        try
        {
            payload = JsonSerializer.Deserialize<AuditPayload>(jsonSpan.ToString(), _opts);
        }
        catch (JsonException) { return false; }

        return payload is { v: SchemaVersion };
    }

    private static double Round(double v) => Math.Round(v, 4, MidpointRounding.AwayFromZero);

    public sealed record FrontierItem(string m, double[] s, double w);

    public sealed record AuditPayload(
        int v,
        string winner,
        double weighted,
        List<FrontierItem> frontier,
        List<string> dropped);
}
