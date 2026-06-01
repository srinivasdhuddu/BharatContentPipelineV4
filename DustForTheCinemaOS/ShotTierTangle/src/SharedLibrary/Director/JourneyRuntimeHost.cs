// BCOS-D10 — JourneyRuntimeHost: the conductor.
//
// Takes a JourneyScript → produces a single deterministic JourneyRun
// emission that stitches:
//   D5 JourneyCompiler  (D1 SequencePlan + D2 Telugu + D3 VoicePick)
//   D6 RenderEngineRouterAdapter      (per-shot tier route + clamps)
//   D8 LocationBakeAtlasIndex         (per-sequence atlas hit/miss)
//   D9 CharacterBakeRouter            (per-shot character resolution)
//
// **Plan emission only.** No render, no IO, no clock.
//
// Reason namespace: "VL.cog.dir.journey.runtime".
// Charter: sealed records, primary-ctor only, no body validators,
//          pure-static logic, deterministic, no IO/clock.
//          Refuses (does not throw) on any upstream refusal; the upstream
//          Ns reason is surfaced verbatim inside the JourneyRun.Reason.

using System.Globalization;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Director;

/// <summary>
/// Top emission of the JourneyRuntimeHost. Every field is deterministic
/// over the inputs; replaying the same inputs yields a byte-identical
/// <see cref="JourneyRunHash"/>.
/// </summary>
public sealed record JourneyRun(
    bool Ok,
    JourneyCompileResult Compile,
    RouteOutcome? Route,
    IReadOnlyList<AtlasReuseVerdict> AtlasVerdicts,
    IReadOnlyList<CharacterRouteOutcome> CharacterOutcomes,
    string JourneyRunHash,
    string Reason);

/// <summary>Pure-static conductor.</summary>
public static class JourneyRuntimeHost
{
    private const string Ns = "VL.cog.dir.journey.runtime";

    /// <summary>
    /// Compose a journey run. Each input has an explicit shape — the host
    /// never reaches outside its arguments. <paramref name="beatCharacters"/>
    /// maps <c>BeatId → characterIds</c>; missing entries default to empty.
    /// <paramref name="sequenceAtlasKeys"/> maps <c>SequenceId → atlas key</c>;
    /// missing entries skip the atlas lookup for that sequence.
    /// </summary>
    public static JourneyRun Compose(
        JourneyScript script,
        INativityVoiceRouter router,
        IAtlasStore atlasStore,
        ICharacterBakeStore characterStore,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? beatCharacters = null,
        IReadOnlyDictionary<string, LocationAtlasKey>? sequenceAtlasKeys = null,
        FilmRouteBudget? budget = null)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(atlasStore);
        ArgumentNullException.ThrowIfNull(characterStore);

        // Step 1 — D5 compile.
        var compile = JourneyCompiler.Compile(script, router);
        if (!compile.Ok || compile.Plan is null)
        {
            return Fail(compile, reason: $"{Ns}|refuse:compile:{compile.Reason}");
        }

        var plan = compile.Plan.ShotPlan;
        var actualBudget = budget ?? RenderEngineRouterAdapter.DefaultBudget;

        // Step 2 — D6 router.
        var route = RenderEngineRouterAdapter.Route(plan, actualBudget);
        if (!route.Ok)
        {
            return new JourneyRun(
                Ok: false,
                Compile: compile,
                Route: route,
                AtlasVerdicts: Array.Empty<AtlasReuseVerdict>(),
                CharacterOutcomes: Array.Empty<CharacterRouteOutcome>(),
                JourneyRunHash: "",
                Reason: $"{Ns}|refuse:route:{route.Refusal ?? "unknown"}");
        }

        // Step 3 — D8 per-sequence atlas (only when caller provided a key).
        var atlasVerdicts = new List<AtlasReuseVerdict>();
        if (sequenceAtlasKeys is not null)
        {
            foreach (var seq in compile.Plan.Sequences)
            {
                if (!sequenceAtlasKeys.TryGetValue(seq.SequenceId, out var key))
                    continue;
                atlasVerdicts.Add(LocationBakeAtlasIndex.Lookup(key, atlasStore));
            }
        }

        // Step 4 — D9 per-shot character routing.
        var characterOutcomes = new List<CharacterRouteOutcome>(plan.Shots.Count);
        foreach (var shot in plan.Shots)
        {
            var chars = ResolveCharacters(beatCharacters, shot.BeatId, shot.Characters);
            var outcome = CharacterBakeRouter.Route(chars, characterStore, shot.BeatId);
            characterOutcomes.Add(outcome);
        }

        var firstCharRefusal = characterOutcomes
            .FirstOrDefault(o => !o.Ok)?.Refusal;
        if (firstCharRefusal is not null)
        {
            return new JourneyRun(
                Ok: false,
                Compile: compile,
                Route: route,
                AtlasVerdicts: atlasVerdicts,
                CharacterOutcomes: characterOutcomes,
                JourneyRunHash: "",
                Reason: $"{Ns}|refuse:character:{firstCharRefusal}");
        }

        // Step 5 — hash.
        var hash = JourneyRunHasher.Compute(
            compile.Plan.JourneyHash, route, atlasVerdicts, characterOutcomes);

        return new JourneyRun(
            Ok: true,
            Compile: compile,
            Route: route,
            AtlasVerdicts: atlasVerdicts,
            CharacterOutcomes: characterOutcomes,
            JourneyRunHash: hash,
            Reason: string.Format(CultureInfo.InvariantCulture,
                "{0}|ok:shots={1}:sequences={2}:tierE={3}:atlas={4}",
                Ns, plan.Shots.Count, compile.Plan.Sequences.Count,
                route.TierEShotCount, atlasVerdicts.Count));
    }

    private static IReadOnlyList<string> ResolveCharacters(
        IReadOnlyDictionary<string, IReadOnlyList<string>>? map,
        string beatId,
        IReadOnlyList<string> shotChars)
    {
        if (map is not null && map.TryGetValue(beatId, out var fromMap) && fromMap is not null)
            return fromMap;
        return shotChars ?? Array.Empty<string>();
    }

    private static JourneyRun Fail(JourneyCompileResult compile, string reason)
        => new(
            Ok: false,
            Compile: compile,
            Route: null,
            AtlasVerdicts: Array.Empty<AtlasReuseVerdict>(),
            CharacterOutcomes: Array.Empty<CharacterRouteOutcome>(),
            JourneyRunHash: "",
            Reason: reason);
}

/// <summary>Pure-static Blake2b-256 hasher over the canonical run body.</summary>
public static class JourneyRunHasher
{
    /// <summary>Canonical text form (the bytes that are hashed).</summary>
    public static string CanonicalText(
        string journeyHash,
        RouteOutcome route,
        IReadOnlyList<AtlasReuseVerdict> atlas,
        IReadOnlyList<CharacterRouteOutcome> chars)
    {
        var sb = new StringBuilder(512);
        sb.Append("v1|j=").Append(journeyHash);
        sb.Append("|route.ok=").Append(route.Ok ? "1" : "0")
          .Append("|route.tierE=").Append(route.TierEShotCount.ToString(CultureInfo.InvariantCulture))
          .Append("|route.refusal=").Append(route.Refusal ?? "");
        for (var i = 0; i < route.ShotOutcomes.Count; i++)
        {
            var s = route.ShotOutcomes[i];
            sb.Append("|s").Append(i.ToString(CultureInfo.InvariantCulture))
              .Append(':').Append(s.Tier?.ToString() ?? "-")
              .Append(':').Append(s.Engine)
              .Append(':').Append(s.Accepted ? "1" : "0")
              .Append(':').Append(s.LipSyncWillApply ? "1" : "0");
        }
        sb.Append("|atlas.n=").Append(atlas.Count.ToString(CultureInfo.InvariantCulture));
        for (var i = 0; i < atlas.Count; i++)
        {
            sb.Append("|a").Append(i.ToString(CultureInfo.InvariantCulture))
              .Append(':').Append(atlas[i].Outcome)
              .Append(':').Append(atlas[i].KeyHashHex);
        }
        sb.Append("|chars.n=").Append(chars.Count.ToString(CultureInfo.InvariantCulture));
        for (var i = 0; i < chars.Count; i++)
        {
            var o = chars[i];
            sb.Append("|c").Append(i.ToString(CultureInfo.InvariantCulture))
              .Append(':').Append(o.Ok ? "1" : "0")
              .Append(':').Append(o.Entries.Count.ToString(CultureInfo.InvariantCulture));
            for (var j = 0; j < o.Entries.Count; j++)
            {
                var e = o.Entries[j];
                sb.Append(':').Append(e.CharacterId)
                  .Append('=').Append(e.Lock?.ContentHashHex ?? "-");
            }
        }
        return sb.ToString();
    }

    public static string Compute(
        string journeyHash,
        RouteOutcome route,
        IReadOnlyList<AtlasReuseVerdict> atlas,
        IReadOnlyList<CharacterRouteOutcome> chars)
    {
        var bytes  = Encoding.UTF8.GetBytes(CanonicalText(journeyHash, route, atlas, chars));
        var result = Blake2bHash.Hash(bytes, 32);
        var sb = new StringBuilder(64);
        foreach (var b in result.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}
