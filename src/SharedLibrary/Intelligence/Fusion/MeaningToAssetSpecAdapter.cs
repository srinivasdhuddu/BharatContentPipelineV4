// Bharat Cinema OS · Fusion F3 — Meaning → Librarian spec adapter.
//
// Pure-static, stateless (Lock-Practice Charter rule #7). One entry
// point: Translate(spec, bundle, nativityBcp47) → LibrarianRequest.
// Ns = "cinema.fusion.adapter" echoed in every reason (charter #5).
//
// Determinism contract (charter #4): same (spec, bundle, nativity)
// → byte-equal LibrarianRequest. Output spec list is sorted by
// (Kind, Name) so callers get stable ordering regardless of the
// insertion sequence used internally.
//
// HONEST SCOPE (charter #12):
//   - F3 does NOT call IGlobalLibrarian.ResolveBatch — that's F5's
//     orchestrator territory. F3 builds the input shape only.
//   - F3 re-derives the P0i EmergentBeatProposal + P0h
//     CinematicGravityTensor by replaying the deterministic chain
//     inputs from the spec. This is safe (pillars are pure-static)
//     and avoids extending F2's contract.
//   - Symbol→Kind table is FROZEN. Adding a new SymbolToken to P0f
//     without updating this table will throw at runtime — a loud
//     signal, not a silent fallback (charter "never silent fallback").
//   - HDRI env hint composition is documented inline. Tie-break is
//     deterministic: argmax cell ties resolve to lowest CellId
//     (ordinal); beat axis ties resolve to lowest enum index.

using System.Collections.Immutable;
using CinemaOS.Ccg;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Symbol;
using CinemaOS.World;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Fusion;

/// <summary>
/// Input payload the F5 orchestrator will hand to
/// <c>IGlobalLibrarian.ResolveBatch(Specs)</c>. Sealed primary-ctor
/// per charter #6.
/// </summary>
public sealed record LibrarianRequest(
    KernelTraceId TraceId,
    string NativityBcp47,
    ImmutableArray<AssetSearchSpec> Specs,
    string Reason);

/// <summary>
/// Translates a <see cref="CinemaStorySpec"/> + its signed
/// <see cref="MeaningBundle"/> into the librarian request payload.
/// </summary>
public static class MeaningToAssetSpecAdapter
{
    /// <summary>Reason-trace namespace (charter rule #5).</summary>
    public const string Ns = "cinema.fusion.adapter";

    /// <summary>
    /// Build a librarian request for one story. Output spec list is
    /// sorted by (Kind, Name). Throws on unknown SymbolToken or
    /// empty nativity (no silent fallback — charter rule #7 cousin).
    /// </summary>
    public static LibrarianRequest Translate(
        CinemaStorySpec spec,
        MeaningBundle bundle,
        string nativityBcp47)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(bundle);
        if (string.IsNullOrWhiteSpace(nativityBcp47))
        {
            throw new ArgumentException(
                $"{Ns}.translate.nativity-required",
                nameof(nativityBcp47));
        }

        // --- Re-derive beat + tensor deterministically (honest scope). --
        var emptyField = EmotionalFieldSolver.Empty(
            spec.TimestampUtc, spec.FieldCellCount,
            spec.FieldDecay, spec.FieldPropagation);
        var (seededField, _) = EmotionalFieldSolver.ApplyImpulses(
            emptyField, spec.Impulses);
        var (propagatedField, _) = EmotionalFieldSolver.Propagate(
            seededField);
        var (symbolModulatedField, _) = SymbolLexicon.Apply(
            propagatedField, spec.SymbolTags);

        var worldOutput = WorldTick.Advance(new WorldTickInput(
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
        var beat = EmergentBeatProposer.Propose(scene);

        // --- Build the spec list. -----------------------------------------
        var builder = ImmutableArray.CreateBuilder<AssetSearchSpec>();

        // 1. One Rig spec per character. Name = characterId (canonical
        //    lowercase). Cues = the character's dominant pressure axis +
        //    the spec's nativity. Hard-blocked cues kept empty here;
        //    AL10 will block on its own cultural-cue ledger later.
        foreach (var character in spec.Characters)
        {
            var name = (character.CharacterId ?? string.Empty)
                .ToLowerInvariant();
            var dominant = DominantAxisName(character);
            builder.Add(new AssetSearchSpec(
                Kind: AssetKind3D.Rig,
                Bcp47: nativityBcp47,
                Name: name,
                StyleHash: null,
                RequiredCues: ImmutableArray.Create(dominant),
                HardBlockedCues: ImmutableArray<string>.Empty));
        }

        // 2. One spec per UNIQUE non-None symbol token. Frozen
        //    SymbolToken -> AssetKind3D table; throws on unknown.
        var seenTokens = new HashSet<SymbolToken>();
        foreach (var tag in spec.SymbolTags)
        {
            if (tag.Token == SymbolToken.None) continue;
            if (!seenTokens.Add(tag.Token)) continue;
            var kind = MapSymbolToKind(tag.Token);
            var name = tag.Token.ToString().ToLowerInvariant();
            builder.Add(new AssetSearchSpec(
                Kind: kind,
                Bcp47: nativityBcp47,
                Name: name,
                StyleHash: null,
                RequiredCues: ImmutableArray.Create(name),
                HardBlockedCues: ImmutableArray<string>.Empty));
        }

        // 3. One HDRI env spec composed from
        //    (beat.BeatKind, beat.DominantAxis, tensor argmax cell).
        var argmaxCellId = TensorArgmaxCellId(tensor);
        var beatKindCanon =
            (beat.BeatKind ?? "stillness").ToLowerInvariant();
        var hdriName = string.Concat(
            beatKindCanon, "-",
            beat.DominantAxis.ToString().ToLowerInvariant(), "-",
            argmaxCellId.ToLowerInvariant());
        builder.Add(new AssetSearchSpec(
            Kind: AssetKind3D.EnvHdri,
            Bcp47: nativityBcp47,
            Name: hdriName,
            StyleHash: null,
            RequiredCues: ImmutableArray.Create(
                beatKindCanon,
                beat.DominantAxis.ToString().ToLowerInvariant()),
            HardBlockedCues: ImmutableArray<string>.Empty));

        // --- Deterministic ordering: (Kind ordinal, Name ordinal). -------
        var sorted = builder
            .OrderBy(s => (int)s.Kind)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ToImmutableArray();

        var reason =
            $"{Ns}.translate.trace={bundle.TraceId.Value}." +
            $"nativity={nativityBcp47}.specs={sorted.Length}." +
            $"chars={spec.Characters.Length}." +
            $"tokens={seenTokens.Count}.hdri={hdriName}";

        return new LibrarianRequest(
            TraceId: bundle.TraceId,
            NativityBcp47: nativityBcp47,
            Specs: sorted,
            Reason: reason);
    }

    /// <summary>
    /// Frozen translation table — Symbol token to 3D asset KIND.
    /// Throws (NotSupportedException) on any token not in the table:
    /// this is the loud-fail discipline charter requires. Adding a
    /// new <see cref="SymbolToken"/> requires extending this table.
    /// </summary>
    public static AssetKind3D MapSymbolToKind(SymbolToken token) =>
        token switch
        {
            SymbolToken.Rain       => AssetKind3D.Vfx,
            SymbolToken.Mirror     => AssetKind3D.Prop,
            SymbolToken.Fog        => AssetKind3D.Vfx,
            SymbolToken.Corridor   => AssetKind3D.Prop,
            SymbolToken.Sunset     => AssetKind3D.EnvHdri,
            SymbolToken.Dust       => AssetKind3D.Vfx,
            SymbolToken.Threshold  => AssetKind3D.Prop,
            SymbolToken.EmptyChair => AssetKind3D.Prop,
            SymbolToken.None       => throw new NotSupportedException(
                $"{Ns}.symbol.none-not-mappable"),
            _ => throw new NotSupportedException(
                $"{Ns}.symbol.unknown={token}"),
        };

    /// <summary>
    /// Tensor argmax cell — the CellId with the highest Γ. Ties
    /// resolve to the lowest CellId (ordinal) for determinism.
    /// </summary>
    public static string TensorArgmaxCellId(
        CinematicGravityTensor tensor)
    {
        if (tensor.Cells.Length == 0) return "0000";
        var best = tensor.Cells[0];
        foreach (var cell in tensor.Cells)
        {
            if (cell.Gamma > best.Gamma)
            {
                best = cell;
            }
            else if (cell.Gamma == best.Gamma &&
                StringComparer.Ordinal.Compare(
                    cell.CellId, best.CellId) < 0)
            {
                best = cell;
            }
        }
        return best.CellId;
    }

    private static string DominantAxisName(
        CharacterPressure character)
    {
        if (character.Pressures.Length == 0)
        {
            return "calm";
        }
        var bestIdx = 0;
        var bestVal = character.Pressures[0];
        for (var i = 1; i < character.Pressures.Length; i++)
        {
            if (character.Pressures[i] > bestVal)
            {
                bestIdx = i;
                bestVal = character.Pressures[i];
            }
        }
        return ((CharacterPressureAxis)bestIdx)
            .ToString().ToLowerInvariant();
    }
}
