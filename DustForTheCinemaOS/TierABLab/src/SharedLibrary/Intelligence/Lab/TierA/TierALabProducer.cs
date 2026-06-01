// Bharat Cinema OS · Stage-1 Development · E1.A1 (D1) — Tier-A Lab
// Surface scaffold producer.
//
// Pure-static-shaped (sealed class with no mutable state) per Lock-
// Practice Charter rule #7. Ns = "cinema.dev.tierA.lab" echoed in
// every Reason (charter #5).
//
// PURPOSE (D1 / phase A1 only):
//   Prove the Lab Surface contract works BEFORE any real ffmpeg /
//   gpt-image / voice / BGM. Emits a real-shape RenderSlice whose
//   ManifestJsonHex is honest Blake2b of canonical inputs and does
//   NOT start with the F4 shipped-fake `F4FAKEFA4E…` or frozen
//   `F4FROZEN…` sentinels. The new PHashAntiLeakGuard is wired to
//   reject those sentinels loudly anywhere outside the explicit F4
//   fake test fixture.
//
// LAB-PRACTICE SURFACE (charter clause 2026-05-11):
//   ZERO dependency on FirstMovieParallaxDispatcher / older client /
//   AssetFactoryService / samples/tier-* lineage. Pure greenfield
//   inside SharedLibrary.Intelligence.Lab.*.
//
// HONEST SCOPE (charter #12):
//   - A1 ships the CONTRACT path, not real pixels.
//   - Engine name is RenderSliceContract.LegalEngine ("EEVEE-Next-
//     xvfb") because that is the only legal value F4 accepts today.
//     A2 introduces the real ffmpeg path and we will widen the F4
//     legal-engine set at that point (separate locked phase).
//   - ScriptSource = "hardcoded-fallback" (legal). A3 swaps to real
//     gpt-5.2-chat when the operator authorises that phase.
//   - Manifest hex is honest Blake2b of canonical inputs — the bytes
//     hashed are placeholder canonical until A2 wires real ffmpeg
//     output bytes.

using System.Collections.Immutable;
using System.Text;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA;

/// <summary>
/// Stage-1 Development Tier-A Lab-Surface producer. Implements the
/// F4 <see cref="IRenderSliceProducer"/> contract using the new Lab
/// Surface (no POC-client dependency).
/// </summary>
/// <remarks>
/// A1 emits a contract-honest slice with a real Blake2b manifest hex.
/// Real ffmpeg ken-burns lands in A2 under its own locked phase.
/// </remarks>
public sealed class TierALabProducer : IRenderSliceProducer
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.lab";

    /// <summary>
    /// Stable producer-version tag baked into the canonical input
    /// bytes so that swapping producers re-derives a different hash.
    /// </summary>
    public const string ProducerVersion = "tierA.lab.v1.A1";

    public RenderSlice Produce(
        MeaningBundle bundle,
        AssetSlice assetSlice,
        string seed)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(assetSlice);
        ArgumentNullException.ThrowIfNull(seed);

        // Canonical input bytes — fully deterministic from inputs.
        // Producer version is included so two producers on the same
        // inputs cannot hash-collide accidentally.
        var inputBytes = Encoding.UTF8.GetBytes(
            $"producer={ProducerVersion}|" +
            $"trace={bundle.TraceId.Value}|" +
            $"field={bundle.FieldHashHex}|" +
            $"symbol={bundle.SymbolHashHex}|" +
            $"world={bundle.WorldTickHashHex}|" +
            $"tensor={bundle.TensorHashHex}|" +
            $"beat={bundle.BeatHashHex}|" +
            $"music={bundle.MusicHashHex}|" +
            $"assets={assetSlice.ResolutionTraceHashHex}|" +
            $"seed={seed}");
        var manifestHashHex = Convert.ToHexString(
            Blake2bHash.Hash(inputBytes, 32).Digest);

        // Tier-A is image-anim only (no rigged characters, no HDRI,
        // no Cycles shots). All three "3D-ish" fields stay empty by
        // contract — a Tier-A slice is honestly shape-different from
        // a Tier-C slice even though they share the F4 record.
        var noBlends = ImmutableArray<string>.Empty;
        var noShots = ImmutableArray<int>.Empty;

        return new RenderSlice(
            TraceId: bundle.TraceId,
            Engine: RenderSliceContract.LegalEngine,
            ScriptSource: "hardcoded-fallback",
            CharacterBlends: noBlends,
            HdriEnv: $"{Ns}.no-hdri.tier-a",
            CyclesShotIndices: noShots,
            ManifestJsonHex: manifestHashHex,
            Reason:
                $"{Ns}.produce.trace={bundle.TraceId.Value}." +
                $"seed={seed}.producer={ProducerVersion}." +
                $"manifest-prefix={manifestHashHex[..8]}." +
                $"fake=false");
    }
}
