// Bharat Cinema OS · Fusion F2 — MeaningBundleProducer.
//
// Pure-static, stateless (Lock-Practice Charter rule #7). One entry
// point. Reason-trace namespace cinema.fusion.meaning (charter #5)
// echoed in every reason this producer emits.
//
// Determinism contract (charter #4): same CinemaStorySpec → byte-
// equal canonical JSON of every pillar output → identical
// per-pillar Blake2bHex → identical MeaningBundle.
//
// Output ordering locked (per lock plan §F2):
//   1. P0e Field        → FieldHashHex
//   2. P0f Symbols      → SymbolHashHex   (over the applied tags)
//   3. P0g WorldTick    → WorldTickHashHex
//   4. P0h Tensor       → TensorHashHex
//   5. P0i Beat         → BeatHashHex
//   6. P0j Music        → MusicHashHex
//
// HONEST SCOPE (charter #12):
//   - This producer never mutates a pillar. It only reads outputs
//     and snapshots their Blake2bHex into a MeaningBundle.
//   - P0i scene-pressure population is the caller's job (via
//     CinemaStorySpec.Characters + .Relations). F2 only solves and
//     proposes the beat.
//   - Music palette is frozen to MotifLibrary.Default() — no SaaS
//     surface (charter "Music must NEVER call external AI music-gen APIs").
//   - CIL constraints surface as hashes only; the cache store
//     itself is post-F5 territory.

using System.Collections.Immutable;
using CinemaOS.Ccg;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Music;
using CinemaOS.Symbol;
using CinemaOS.World;

namespace SharedLibrary.Intelligence.Fusion;

/// <summary>
/// Chains P0e..P0j over a <see cref="CinemaStorySpec"/> and emits a
/// signed-shape <see cref="MeaningBundle"/>.
/// </summary>
public static class MeaningBundleProducer
{
    /// <summary>Reason-trace namespace (charter rule #5).</summary>
    public const string Ns = "cinema.fusion.meaning";

    /// <summary>
    /// Run the full Meaning Stack chain over <paramref name="spec"/>
    /// and return the bundle. Deterministic: same spec → same bundle.
    /// </summary>
    public static MeaningBundle Produce(CinemaStorySpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var trace = CinemaFusionBundleOps.NewTraceId(
            jobId: spec.StoryId,
            stageId: "meaning",
            seed: spec.Seed);

        // 1. P0e — seed the emotional field, apply impulses, propagate.
        var emptyField = EmotionalFieldSolver.Empty(
            timestampUtc: spec.TimestampUtc,
            cellCount: spec.FieldCellCount,
            decay: spec.FieldDecay,
            propagation: spec.FieldPropagation);

        var (seededField, _) = EmotionalFieldSolver.ApplyImpulses(
            emptyField, spec.Impulses);

        var (propagatedField, _) = EmotionalFieldSolver.Propagate(
            seededField);

        var fieldHash = EmotionalFieldSolver.Blake2bHex(propagatedField);

        // 2. P0f — apply symbol tags onto the propagated field.
        var (symbolModulatedField, _) = SymbolLexicon.Apply(
            propagatedField, spec.SymbolTags);

        var symbolHash = SymbolLexicon.Blake2bHex(spec.SymbolTags);

        // 3. P0g — Reality Tick (deposits gravity, advances ledger).
        var worldInput = new WorldTickInput(
            SceneId: spec.StoryId,
            Timestamp: spec.TimestampUtc,
            Field: symbolModulatedField,
            SymbolTags: spec.SymbolTags,
            GravityBindings: spec.GravityBindings,
            PriorGravity: new MemoryGravityField(
                ImmutableArray<GravityNode>.Empty),
            PriorLedger:
                ImmutableArray<CinemaOS.Pcr.WorldStateTransition>.Empty,
            PriorStateAssetSha: "sha-genesis-" + spec.StoryId,
            NewStateAssetSha: "sha-" + spec.StoryId + "-tick",
            Mutations: ImmutableArray<CinemaOS.Pcr.Mutation>.Empty);

        var worldOutput = WorldTick.Advance(worldInput);
        var worldHash = WorldTick.Blake2bHex(worldOutput);

        // 4. P0h — Cinematic Gravity Tensor over the post-tick field.
        var tensorInput = new GravityTensorInput(
            Timestamp: spec.TimestampUtc,
            Field: worldOutput.Field,
            SymbolTags: spec.SymbolTags,
            GravityBindings: spec.GravityBindings,
            Gravity: worldOutput.Gravity,
            WeightEmotional: 0.40,
            WeightSymbolic: 0.30,
            WeightSpatial: 0.20,
            WeightMemory: 0.10);

        var tensor = GravityTensorBuilder.Build(tensorInput);
        var tensorHash = GravityTensorBuilder.Blake2bHex(tensor);

        // 5. P0i — Character Pressure → Emergent Beat.
        //    Population is provided by the spec; F2 just solves +
        //    proposes. If no characters were supplied the proposer
        //    will still emit a deterministic stillness beat.
        var scene = CharacterPressureSolver.Empty(spec.TimestampUtc);
        foreach (var character in spec.Characters)
        {
            (scene, _) = CharacterPressureSolver.WithCharacter(
                scene, character);
        }
        foreach (var relation in spec.Relations)
        {
            (scene, _) = CharacterPressureSolver.WithRelation(
                scene, relation);
        }
        (scene, _) = CharacterPressureSolver.Solve(scene);

        var beatProposal = EmergentBeatProposer.Propose(scene);
        var beatHash = EmergentBeatProposer.Blake2bHex(beatProposal);

        // 6. P0j — Symbolic music brain over field + tensor.
        var palette = MotifLibrary.Default();
        var musicProposal = MotifBrain.Propose(
            timestamp: spec.TimestampUtc,
            field: worldOutput.Field,
            tensor: tensor,
            palette: palette);
        var musicHash = MotifBrain.Blake2bHex(musicProposal);

        var reason =
            $"{Ns}.produce.trace={trace.Value}.seed={spec.Seed}." +
            $"story={spec.StoryId}.cells={spec.FieldCellCount}." +
            $"chars={spec.Characters.Length}.tags={spec.SymbolTags.Length}";

        return new MeaningBundle(
            TraceId: trace,
            FieldHashHex: fieldHash,
            SymbolHashHex: symbolHash,
            WorldTickHashHex: worldHash,
            TensorHashHex: tensorHash,
            BeatHashHex: beatHash,
            MusicHashHex: musicHash,
            Reason: reason);
    }
}
