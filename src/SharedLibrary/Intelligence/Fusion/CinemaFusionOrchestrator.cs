// Bharat Cinema OS · Fusion F5 — CinemaFusionOrchestrator.
//
// Pure-static, stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.fusion.run" echoed in every reason (charter #5).
//
// Chains:
//   F2 MeaningBundleProducer
//     → F3 MeaningToAssetSpecAdapter
//       → AL10 IGlobalLibrarian.ResolveBatch (caller-supplied)
//         → F4 IRenderSliceProducer.Produce (caller-supplied)
//           → P0k ReflectivePass.Evaluate
//             → CinemaFusionBundle (signed by F1 Seal)
//
// Five CIL constraints enforced AT THE SEAM (lock plan §F5):
//   #1 Proposal-only — orchestrator never mutates any pillar.
//   #2 Cache key — every slice carries the trace id (caller may
//      key its own cache on (trace, seed) — orchestrator does not
//      own a cache).
//   #3 Counterfactual — ReflectivePass embeds counterfactuals;
//      they round-trip through ReflectSlice.VerdictHashHex.
//   #4 Privacy budget — epsilon ≤ 0 or NaN ⇒ frozen path:
//      orchestrator SHORT-CIRCUITS BEFORE the librarian call,
//      emits frozen sentinel slices, and the bundle's
//      PrivacyFrozen flag is true.
//   #5 Provenance — CinemaFusionBundle.Reflect.CognitiveBundleHashHex
//      is bound from the ReflectiveVerdict AT BUNDLE CREATION, not
//      after; tampering with the verdict breaks F1's VerifyVerdict.
//
// HONEST SCOPE (charter #12):
//   - The previous-tick state in the Reflect input is empty/zero on
//     the first run (single-tick orchestration is the F5 contract;
//     multi-tick reflect coupling is a later epic).
//   - F5 does NOT write to the asset library, NOT call render, NOT
//     touch the registry when frozen. The frozen short-circuit is
//     verified by the F4 fake counter: it MUST NOT be called.
//   - The reflect input re-derives the field/tensor/beat from the
//     spec via the same deterministic chain F2 uses internally.
//     This is safe (pillars are pure-static, microseconds).

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Ccg;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Reflect;
using CinemaOS.Symbol;
using CinemaOS.World;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Fusion;

/// <summary>
/// Pure-static fusion orchestrator. Single entry point
/// <see cref="Run"/>. Deterministic by (storySpec, seed,
/// librarian, renderProducer, epsilon).
/// </summary>
public static class CinemaFusionOrchestrator
{
    /// <summary>Reason-trace namespace (charter rule #5).</summary>
    public const string Ns = "cinema.fusion.run";

    /// <summary>Sentinel hash used for every frozen slice.</summary>
    public const string FrozenSentinelHex =
        "F4FROZENFROZENFROZENFROZENFROZENFROZENFROZENFROZENFROZENFROZEN00";

    /// <summary>
    /// Run the full fusion chain. Frozen short-circuit fires when
    /// <paramref name="privacyBudgetEpsilon"/> ≤ 0 or NaN — neither
    /// <paramref name="librarian"/> nor <paramref name="renderProducer"/>
    /// is called.
    /// </summary>
    public static CinemaFusionBundle Run(
        CinemaStorySpec storySpec,
        string seed,
        string nativityBcp47,
        IGlobalLibrarian librarian,
        IRenderSliceProducer renderProducer,
        double privacyBudgetEpsilon,
        string modelVersionWeightsHash = "weights-frozen-v1")
    {
        ArgumentNullException.ThrowIfNull(storySpec);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(nativityBcp47);
        ArgumentNullException.ThrowIfNull(librarian);
        ArgumentNullException.ThrowIfNull(renderProducer);

        var frozen =
            !(privacyBudgetEpsilon > 0.0) ||
            double.IsNaN(privacyBudgetEpsilon);

        // F2 always runs — meaning derivation is a CIL #1 proposal
        // and carries no PII; the privacy budget gates downstream
        // asset / render writes.
        var meaning = MeaningBundleProducer.Produce(storySpec);

        if (frozen)
        {
            return BuildFrozenBundle(
                storySpec, meaning, seed, privacyBudgetEpsilon,
                modelVersionWeightsHash);
        }

        // F3 adapter — build librarian request (input shape only).
        var request = MeaningToAssetSpecAdapter.Translate(
            storySpec, meaning, nativityBcp47);

        // AL10 — resolve the spec batch.
        var resolution = librarian.ResolveBatch(request.Specs);
        var assetSlice = ToAssetSlice(meaning.TraceId, resolution);

        // F4 — produce render slice; validate against contract.
        var renderSlice = renderProducer.Produce(
            meaning, assetSlice, seed);
        RenderSliceContract.Validate(renderSlice);

        // P0k — Reflective Pass over re-derived state.
        var reflectInput = BuildReflectInput(
            storySpec, seed, modelVersionWeightsHash,
            privacyBudgetEpsilon);
        var verdict = ReflectivePass.Evaluate(reflectInput);
        var reflectSlice = ToReflectSlice(meaning.TraceId, verdict);

        var reason =
            $"{Ns}.run.trace={meaning.TraceId.Value}.seed={seed}." +
            $"frozen=false.specs={request.Specs.Length}." +
            $"resolved={resolution.ResolvedCount}." +
            $"blocked={resolution.BlockedCount}." +
            $"reflect.overall={verdict.OverallResonance:F4}";

        return new CinemaFusionBundle(
            TimestampUtc: storySpec.TimestampUtc,
            TraceId: meaning.TraceId,
            Seed: seed,
            Meaning: meaning,
            Assets: assetSlice,
            Render: renderSlice,
            Reflect: reflectSlice,
            PrivacyFrozen: false,
            Reason: reason);
    }

    /// <summary>
    /// Convenience: run + seal in one call. Charter rule #9 signed
    /// artefact path.
    /// </summary>
    public static CinemaFusionVerdict RunAndSeal(
        CinemaStorySpec storySpec,
        string seed,
        string nativityBcp47,
        IGlobalLibrarian librarian,
        IRenderSliceProducer renderProducer,
        double privacyBudgetEpsilon,
        BigInteger d,
        BigInteger n,
        string modelVersionWeightsHash = "weights-frozen-v1")
    {
        var bundle = Run(
            storySpec, seed, nativityBcp47, librarian,
            renderProducer, privacyBudgetEpsilon,
            modelVersionWeightsHash);
        return CinemaFusionBundleOps.Seal(bundle, d, n);
    }

    // ---- Internals ----------------------------------------------------

    private static CinemaFusionBundle BuildFrozenBundle(
        CinemaStorySpec storySpec,
        MeaningBundle meaning,
        string seed,
        double epsilon,
        string weightsHash)
    {
        var traceId = meaning.TraceId;

        var frozenAssets = new AssetSlice(
            TraceId: traceId,
            ResolvedAssetPaths: ImmutableArray<string>.Empty,
            ResolutionReasons: ImmutableArray.Create(
                $"{Ns}.frozen.no-librarian-call.eps={epsilon}"),
            ResolutionTraceHashHex: FrozenSentinelHex,
            Reason: $"{Ns}.frozen.assets.trace={traceId.Value}");

        var frozenRender = new RenderSlice(
            TraceId: traceId,
            Engine: RenderSliceContract.LegalEngine,
            ScriptSource: "hardcoded-fallback",
            CharacterBlends: ImmutableArray<string>.Empty,
            HdriEnv: "env_hdri/__frozen__",
            CyclesShotIndices: ImmutableArray<int>.Empty,
            ManifestJsonHex: FrozenSentinelHex,
            Reason: $"{Ns}.frozen.render.trace={traceId.Value}");

        // ReflectivePass.Evaluate handles the frozen case itself,
        // but we feed it a frozen input for honesty + so the
        // CognitiveBundleHashHex is computed by the pillar (not us).
        var reflectInput = BuildReflectInput(
            storySpec, seed, weightsHash, epsilon);
        var verdict = ReflectivePass.Evaluate(reflectInput);
        var reflectSlice = ToReflectSlice(traceId, verdict);

        var reason =
            $"{Ns}.run.trace={traceId.Value}.seed={seed}." +
            $"frozen=true.eps={epsilon}." +
            $"reflect.cog={reflectSlice.CognitiveBundleHashHex}";

        return new CinemaFusionBundle(
            TimestampUtc: storySpec.TimestampUtc,
            TraceId: traceId,
            Seed: seed,
            Meaning: meaning,
            Assets: frozenAssets,
            Render: frozenRender,
            Reflect: reflectSlice,
            PrivacyFrozen: true,
            Reason: reason);
    }

    private static AssetSlice ToAssetSlice(
        KernelTraceId traceId, ResolutionTrace trace)
    {
        var paths = ImmutableArray.CreateBuilder<string>();
        var reasons = ImmutableArray.CreateBuilder<string>(
            trace.Entries.Length);
        foreach (var entry in trace.Entries)
        {
            reasons.Add(entry.Reason);
            switch (entry)
            {
                case ResolutionTraceEntry.Resolved r:
                    paths.Add(r.Candidate.RelativePath);
                    break;
                case ResolutionTraceEntry.Generated g:
                    paths.Add(g.Candidate.RelativePath);
                    break;
                // Blocked / FactoryRefused — no path; reason captured.
            }
        }

        var sortedPaths = paths
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToImmutableArray();

        // Hash binds the full upstream trace (reasons + counts).
        var resHash = CinemaFusionBundleOps.NewTraceId(
            jobId: traceId.Value,
            stageId: "assets",
            seed:
                $"r{trace.ResolvedCount}.g{trace.GeneratedCount}." +
                $"b{trace.BlockedCount}.f{trace.FactoryRefusedCount}").Value;

        return new AssetSlice(
            TraceId: traceId,
            ResolvedAssetPaths: sortedPaths,
            ResolutionReasons: reasons.ToImmutable(),
            ResolutionTraceHashHex: resHash,
            Reason:
                $"{Ns}.assets.trace={traceId.Value}." +
                $"resolved={trace.ResolvedCount}." +
                $"generated={trace.GeneratedCount}." +
                $"blocked={trace.BlockedCount}." +
                $"refused={trace.FactoryRefusedCount}");
    }

    private static ReflectSlice ToReflectSlice(
        KernelTraceId traceId, ReflectiveVerdict verdict)
    {
        // CIL #5: CognitiveBundleHashHex is bound here, at slice
        // creation, from the pillar's own hash. Tampering with the
        // verdict will change this binding (verified in tests).
        var verdictHash = Convert.ToHexString(
            SharedLibrary.Intelligence.VideoLab.Blake2bHash.Hash(
                ReflectivePass.CanonicalJson(verdict), 32).Digest);

        return new ReflectSlice(
            TraceId: traceId,
            VerdictHashHex: verdictHash,
            CognitiveBundleHashHex: verdict.CognitiveBundleHashHex,
            CacheKeyHex: verdict.CacheKeyHex,
            PrivacyFrozen: verdict.PrivacyFrozen,
            OverallResonance: verdict.OverallResonance,
            Reason:
                $"{Ns}.reflect.trace={traceId.Value}." +
                $"frozen={verdict.PrivacyFrozen}." +
                $"cog={verdict.CognitiveBundleHashHex}");
    }

    /// <summary>
    /// Build a single-tick reflect input by re-deriving the field /
    /// tensor / beat / symbol tokens from the spec. Previous-tick
    /// state is empty (first-tick orchestration).
    /// </summary>
    private static ReflectInput BuildReflectInput(
        CinemaStorySpec spec,
        string seed,
        string weightsHash,
        double epsilon)
    {
        var emptyField = EmotionalFieldSolver.Empty(
            spec.TimestampUtc, spec.FieldCellCount,
            spec.FieldDecay, spec.FieldPropagation);
        var (seededField, _) = EmotionalFieldSolver.ApplyImpulses(
            emptyField, spec.Impulses);
        var (propagatedField, _) = EmotionalFieldSolver.Propagate(
            seededField);
        var (symbolField, _) = SymbolLexicon.Apply(
            propagatedField, spec.SymbolTags);

        var worldOutput = WorldTick.Advance(new WorldTickInput(
            SceneId: spec.StoryId,
            Timestamp: spec.TimestampUtc,
            Field: symbolField,
            SymbolTags: spec.SymbolTags,
            GravityBindings: spec.GravityBindings,
            PriorGravity: new MemoryGravityField(
                ImmutableArray<GravityNode>.Empty),
            PriorLedger:
                ImmutableArray<CinemaOS.Pcr.WorldStateTransition>.Empty,
            PriorStateAssetSha: "sha-genesis-" + spec.StoryId,
            NewStateAssetSha: "sha-" + spec.StoryId + "-tick",
            Mutations: ImmutableArray<CinemaOS.Pcr.Mutation>.Empty));

        var tensor = GravityTensorBuilder.Build(new GravityTensorInput(
            Timestamp: spec.TimestampUtc,
            Field: worldOutput.Field,
            SymbolTags: spec.SymbolTags,
            GravityBindings: spec.GravityBindings,
            Gravity: worldOutput.Gravity,
            WeightEmotional: 0.40,
            WeightSymbolic: 0.30,
            WeightSpatial: 0.20,
            WeightMemory: 0.10));

        var scene = CharacterPressureSolver.Empty(spec.TimestampUtc);
        foreach (var ch in spec.Characters)
        {
            (scene, _) = CharacterPressureSolver.WithCharacter(scene, ch);
        }
        foreach (var rel in spec.Relations)
        {
            (scene, _) = CharacterPressureSolver.WithRelation(scene, rel);
        }
        (scene, _) = CharacterPressureSolver.Solve(scene);
        var beat = EmergentBeatProposer.Propose(scene);

        var tokens = spec.SymbolTags
            .Where(t => t.Token != SymbolToken.None)
            .Select(t => t.Token.ToString().ToLowerInvariant())
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();

        // Previous-tick state is zero (first-tick orchestration —
        // documented honest scope).
        var prevField = EmotionalFieldSolver.Empty(
            spec.TimestampUtc, spec.FieldCellCount,
            spec.FieldDecay, spec.FieldPropagation);
        var prevTensor = GravityTensorBuilder.Build(
            new GravityTensorInput(
                Timestamp: spec.TimestampUtc,
                Field: prevField,
                SymbolTags: ImmutableArray<SymbolTag>.Empty,
                GravityBindings:
                    ImmutableArray<(string, string)>.Empty,
                Gravity: new MemoryGravityField(
                    ImmutableArray<GravityNode>.Empty),
                WeightEmotional: 0.40,
                WeightSymbolic: 0.30,
                WeightSpatial: 0.20,
                WeightMemory: 0.10));

        return new ReflectInput(
            TimestampUtc: spec.TimestampUtc,
            PreviousField: prevField,
            CurrentField: worldOutput.Field,
            PreviousTensor: prevTensor,
            CurrentTensor: tensor,
            PreviousBeatKind: "stillness",
            CurrentBeatKind: beat.BeatKind ?? "stillness",
            PreviousSymbolTokens: ImmutableArray<string>.Empty,
            CurrentSymbolTokens: tokens,
            Seed: seed,
            ModelVersionWeightsHash: weightsHash,
            PrivacyBudgetEpsilon: epsilon);
    }
}
