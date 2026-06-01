// Bharat Cinema OS · Fusion F4 — Render slice contract + fake.
//
// Pure-static, stateless (Lock-Practice Charter rule #7) where the
// contract permits. Ns = "cinema.fusion.render" echoed in every
// reason (charter #5).
//
// F4 ships the CONTRACT only, plus a deterministic fake for fusion
// tests. Real Tier-C dispatcher wiring is Stage-2 territory and
// uses its own trigger phrase. The fake is engineered to FAIL the
// downstream pHash gate so we cannot accidentally ship it
// (anti-shipped-fake guardrail, lock plan §F4 stage 2).
//
// HONEST SCOPE (charter #12):
//   - The fake produces zero pixels. It only emits a deterministic
//     manifest hex and slice metadata — enough to prove the wiring.
//   - Engine MUST be "EEVEE-Next-xvfb". Validation throws loud on
//     any other value (no silent fallback).
//   - ScriptSource MUST be "gpt-5.2-chat" or "hardcoded-fallback".
//     Same loud-fail discipline.
//   - Real Cycles / real Blender / real GPT calls are out of scope
//     for F4 by design.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Fusion;

/// <summary>
/// The seam Tier-C dispatchers must satisfy. F5
/// <c>CinemaFusionOrchestrator</c> calls
/// <see cref="Produce"/> after AL10 resolves assets and before P0k
/// reflects. Implementations MUST emit a <see cref="RenderSlice"/>
/// whose <c>Engine</c> and <c>ScriptSource</c> pass
/// <see cref="RenderSliceContract.Validate"/>.
/// </summary>
public interface IRenderSliceProducer
{
    /// <summary>
    /// Build a render slice for one story. Deterministic: same
    /// (bundle, assetSlice, seed) → byte-equal <see cref="RenderSlice"/>.
    /// </summary>
    RenderSlice Produce(
        MeaningBundle bundle,
        AssetSlice assetSlice,
        string seed);
}

/// <summary>
/// Pure-static contract validator for <see cref="RenderSlice"/>.
/// Used by tests + F5 orchestrator to refuse out-of-contract slices.
/// </summary>
public static class RenderSliceContract
{
    /// <summary>Reason-trace namespace (charter rule #5).</summary>
    public const string Ns = "cinema.fusion.render";

    /// <summary>
    /// Default Tier-C / Blender legal engine identifier. Retained
    /// as backward-compat scalar — F4 callers and Tier-C lab
    /// producer continue to reference this constant. The full legal
    /// set is <see cref="LegalEngines"/> (widened in D2 to admit
    /// the Tier-A ffmpeg ken-burns surface).
    /// </summary>
    public const string LegalEngine = "EEVEE-Next-xvfb";

    /// <summary>
    /// Frozen legal-engine set. D2 widens from {EEVEE-Next-xvfb}
    /// to {EEVEE-Next-xvfb, ffmpeg-kenburns}. New entries require a
    /// locked phase trigger (charter §1).
    /// </summary>
    public static readonly ImmutableArray<string> LegalEngines =
        ImmutableArray.Create("EEVEE-Next-xvfb", "ffmpeg-kenburns");

    /// <summary>
    /// Legal script sources. D3 added "procedural-gradient-frames".
    /// D4 adds "procedural-gradient-frames-with-audio" for the
    /// voiced+BGM Tier-A producer. New entries require a locked
    /// phase trigger (charter §1).
    /// </summary>
    public static readonly ImmutableArray<string> LegalScriptSources =
        ImmutableArray.Create(
            "gpt-5.2-chat",
            "hardcoded-fallback",
            "procedural-gradient-frames",
            "procedural-gradient-frames-with-audio");

    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> if the slice
    /// is out of contract. Loud-fail by design.
    /// </summary>
    public static void Validate(RenderSlice slice)
    {
        ArgumentNullException.ThrowIfNull(slice);
        if (!LegalEngines.Contains(slice.Engine))
        {
            throw new InvalidOperationException(
                $"{Ns}.contract.illegal-engine={slice.Engine}." +
                $"legal={string.Join('|', LegalEngines)}");
        }
        if (!LegalScriptSources.Contains(slice.ScriptSource))
        {
            throw new InvalidOperationException(
                $"{Ns}.contract.illegal-script-source=" +
                $"{slice.ScriptSource}." +
                $"legal={string.Join('|', LegalScriptSources)}");
        }
    }
}

/// <summary>
/// Deterministic placeholder producer used by fusion tests + F6
/// end-to-end. Engineered to FAIL the pHash gate (manifest hex is
/// a constant sentinel) so a real render pipeline NEVER accepts it
/// as a shippable artefact (lock plan §F4 stage 2).
/// </summary>
public sealed class FakeRenderSliceProducer : IRenderSliceProducer
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "cinema.fusion.render.fake";

    /// <summary>
    /// Sentinel manifest hex the downstream pHash gate is wired to
    /// reject. If a real run ever sees this value, something is
    /// shipping the fake — fail loud.
    /// </summary>
    public const string ShippedFakeSentinelHex =
        "F4FAKEFA4EFAKEFA4EFAKEFA4EFAKEFA4EFAKEFA4EFAKEFA4EFAKEFA4EFAKE00";

    public RenderSlice Produce(
        MeaningBundle bundle,
        AssetSlice assetSlice,
        string seed)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(assetSlice);
        ArgumentNullException.ThrowIfNull(seed);

        // Deterministic manifest body — hash of the inputs, NOT a
        // real Blender manifest. The sentinel hex above is what the
        // pHash gate rejects; we ALSO Blake2b the inputs so two
        // different stories produce different hex prefixes (proves
        // determinism without faking realness).
        var inputBytes = Encoding.UTF8.GetBytes(
            $"{bundle.TraceId.Value}|" +
            $"{bundle.FieldHashHex}|{bundle.SymbolHashHex}|" +
            $"{bundle.WorldTickHashHex}|{bundle.TensorHashHex}|" +
            $"{bundle.BeatHashHex}|{bundle.MusicHashHex}|" +
            $"{assetSlice.ResolutionTraceHashHex}|seed={seed}");
        var inputHash = Blake2bHash.Hash(inputBytes, 32);
        var inputHashHex = Convert.ToHexString(inputHash.Digest);

        // Manifest combines sentinel + input hash so pHash rejects
        // it but determinism is still observable.
        var manifestJsonHex = ShippedFakeSentinelHex + inputHashHex;

        // Character blends derived from resolved Rig paths, sorted
        // ordinally for determinism.
        var blends = assetSlice.ResolvedAssetPaths
            .Where(p => p.Contains("/rig/", StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToImmutableArray();

        // HDRI env path — first env_hdri asset, or sentinel if none.
        var hdri = assetSlice.ResolvedAssetPaths
            .Where(p => p.Contains(
                "/env_hdri/", StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.Ordinal)
            .FirstOrDefault() ?? "env_hdri/__fake_default__";

        // Cycles shot indices — deterministic small fan-out (4 shots)
        // keyed by trace id parity so two stories see two patterns.
        var shotBase = (inputHash.Digest[0] % 4) + 1;
        var shots = ImmutableArray.Create(
            shotBase, shotBase + 1, shotBase + 2, shotBase + 3);

        return new RenderSlice(
            TraceId: bundle.TraceId,
            Engine: RenderSliceContract.LegalEngine,
            ScriptSource: "hardcoded-fallback",
            CharacterBlends: blends,
            HdriEnv: hdri,
            CyclesShotIndices: shots,
            ManifestJsonHex: manifestJsonHex,
            Reason:
                $"{Ns}.produce.trace={bundle.TraceId.Value}." +
                $"seed={seed}.blends={blends.Length}." +
                $"shots={shots.Length}.fake=true");
    }
}
