// Bharat Cinema OS · Stage-1 Development · E1.A1 (D1) — pHash anti-
// shipped-fake leak guard.
//
// Pure-static (Lock-Practice Charter rule #7). Ns =
// "cinema.dev.guard.phash" echoed in every Reason (charter #5).
//
// PURPOSE:
//   Loud-fail the build the moment any RenderSlice carries a
//   manifest hex that starts with the F4 shipped-fake sentinel
//   (FakeRenderSliceProducer.ShippedFakeSentinelHex) or the F5
//   frozen sentinel (CinemaFusionOrchestrator.FrozenSentinelHex)
//   ANYWHERE outside the explicit Fusion fake test fixtures. This
//   is the wall the lab plan §A1 promised: a fake CAN NEVER
//   silently leak past Stage-1 development.
//
// CONTRACT (loud-fail, no silent fallback — charter rule):
//   - Inspect(slice) throws InvalidOperationException if manifest
//     hex starts with either sentinel.
//   - Honest manifest hex (lab producer output) ⇒ method returns
//     normally (no return value — call it for its throw, or wrap
//     and inspect the boolean overload).
//   - TryInspect(slice, out reason) returns false + reason on leak,
//     true + ok-reason on honest manifest. For tests + diagnostics
//     where loud-throw is not desired.
//
// HONEST SCOPE (charter #12):
//   - This guard inspects ONLY the manifest sentinel prefix today.
//     A real perceptual-hash (pHash) of pixel bytes lands in a
//     later phase when real renderers ship. The name "PHash" is
//     reserved here so the API is stable.
//   - The F4 fake fixture file (F6 e2e tests) calls the fake
//     directly and does NOT invoke this guard — that is by design
//     (the fake is expected to fail this guard, which is the
//     guarantee we want).

using SharedLibrary.Intelligence.Fusion;

namespace SharedLibrary.Intelligence.Lab.Guard;

/// <summary>
/// Stateless guard that rejects any <see cref="RenderSlice"/> whose
/// <see cref="RenderSlice.ManifestJsonHex"/> begins with a known
/// shipped-fake sentinel.
/// </summary>
public static class PHashAntiLeakGuard
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.guard.phash";

    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> if the slice's
    /// manifest hex begins with a known sentinel. Loud-fail.
    /// </summary>
    public static void Inspect(RenderSlice slice)
    {
        ArgumentNullException.ThrowIfNull(slice);
        if (TryInspect(slice, out var reason))
        {
            return;
        }
        throw new InvalidOperationException(reason);
    }

    /// <summary>
    /// Non-throwing variant. Returns true (with ok-reason) when the
    /// manifest is honest; returns false (with leak-reason) when a
    /// shipped-fake sentinel is detected.
    /// </summary>
    public static bool TryInspect(RenderSlice slice, out string reason)
    {
        ArgumentNullException.ThrowIfNull(slice);
        var hex = slice.ManifestJsonHex ?? string.Empty;
        var trace = slice.TraceId?.Value ?? "<no-trace>";

        if (hex.StartsWith(
            FakeRenderSliceProducer.ShippedFakeSentinelHex,
            StringComparison.Ordinal))
        {
            reason =
                $"{Ns}.leak.shipped-fake.trace={trace}." +
                $"prefix={hex[..Math.Min(16, hex.Length)]}";
            return false;
        }

        if (hex.StartsWith(
            CinemaFusionOrchestrator.FrozenSentinelHex,
            StringComparison.Ordinal))
        {
            reason =
                $"{Ns}.leak.frozen-sentinel.trace={trace}." +
                $"prefix={hex[..Math.Min(16, hex.Length)]}";
            return false;
        }

        reason =
            $"{Ns}.ok.trace={trace}." +
            $"prefix={(hex.Length >= 8 ? hex[..8] : hex)}";
        return true;
    }
}
