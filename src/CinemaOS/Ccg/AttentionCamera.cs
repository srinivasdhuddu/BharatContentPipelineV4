// Bharat Master P0h — Pillar CCG · Attention Camera.
//
// Replaces the beat-rule camera with one that DERIVES focus from the
// Cinematic Gravity Tensor. Given a CinematicGravityTensor + the
// current gravity bindings, the AttentionCamera picks the argmax-Γ
// cell, looks up the bound target name (if any), and emits an
// AttentionDirective with dwell + intensity.
//
// Pure-static + stateless (charter rule #7). Ns = "cinema.ccg.attention"
// echoed in every reason (charter #5).
//
// Honest scope (charter #12): single-cell argmax with stable
// tie-breaking on lowest CellId. Multi-shot composition (cuts vs
// pans vs holds across multiple ticks) is the Reflective Pass's
// concern in P0k — this phase emits one directive per call.

using System.Collections.Immutable;
using System.Globalization;

namespace CinemaOS.Ccg;

/// <summary>
/// Pillar CCG · pure-static Attention Camera.
/// </summary>
public static class AttentionCamera
{
    private const string Ns = "cinema.ccg.attention";

    /// <summary>Minimum dwell time in seconds for any directive.</summary>
    public const double MinDwellSeconds = 0.5;

    /// <summary>Maximum dwell time in seconds for any directive.</summary>
    public const double MaxDwellSeconds = 4.0;

    /// <summary>
    /// Resolve one directive from the tensor + bindings. Tie-break on
    /// lowest CellId so determinism holds across runs even when two
    /// cells have identical Γ.
    /// </summary>
    public static AttentionDirective Resolve(
        CinematicGravityTensor tensor,
        ImmutableArray<(string TargetPath, string CellId)> bindings)
    {
        if (tensor.Cells.IsDefaultOrEmpty)
        {
            return new AttentionDirective(
                FocusCellId: string.Empty,
                FocusTargetPath: null,
                FocusGamma: 0.0,
                DwellSeconds: MinDwellSeconds,
                Intensity: 0.0,
                Reason: $"{Ns}.resolve.empty");
        }

        var bestIdx = 0;
        for (var i = 1; i < tensor.Cells.Length; i++)
        {
            var c = tensor.Cells[i];
            var b = tensor.Cells[bestIdx];
            if (c.Gamma > b.Gamma)
            {
                bestIdx = i;
            }
            else if (c.Gamma == b.Gamma &&
                     string.CompareOrdinal(c.CellId, b.CellId) < 0)
            {
                bestIdx = i;
            }
        }

        var focus = tensor.Cells[bestIdx];
        string? targetPath = null;
        if (!bindings.IsDefault)
        {
            for (var k = 0; k < bindings.Length; k++)
            {
                if (string.Equals(bindings[k].CellId, focus.CellId,
                    StringComparison.Ordinal))
                {
                    targetPath = bindings[k].TargetPath;
                    break;
                }
            }
        }

        // Dwell scales linearly with Γ; high gravity = longer hold.
        var dwell = MinDwellSeconds +
            (MaxDwellSeconds - MinDwellSeconds) * focus.Gamma;
        var intensity = focus.Gamma;

        var reason =
            $"{Ns}.resolve.cell={focus.CellId}." +
            $"target={(targetPath ?? "<unbound>")}." +
            $"gamma={focus.Gamma.ToString("F4", CultureInfo.InvariantCulture)}." +
            $"dwell={dwell.ToString("F4", CultureInfo.InvariantCulture)}";
        return new AttentionDirective(
            FocusCellId: focus.CellId,
            FocusTargetPath: targetPath,
            FocusGamma: focus.Gamma,
            DwellSeconds: dwell,
            Intensity: intensity,
            Reason: reason);
    }
}
