using System.Text.RegularExpressions;
using SharedLibrary.Enums;
using SharedLibrary.Models.World;

namespace SceneIntelligenceService.Services;

public interface IReasoningEngine
{
    ReasoningLayer Reason(ScriptLayer script);
}

/// <summary>
/// Deterministic, LLM-free reasoning pass for Slice 4. Later slices can swap in
/// an LLM pass fronted by the same interface; ontology stays authoritative.
/// </summary>
public sealed class DeterministicReasoningEngine : IReasoningEngine
{
    private readonly IVerbOntology _verbs;
    public DeterministicReasoningEngine(IVerbOntology verbs) => _verbs = verbs;

    private static readonly (string kw, WeatherState w)[] _weatherMap =
    {
        ("storm",    WeatherState.Storm),
        ("heavy rain", WeatherState.HeavyRain),
        ("rain",     WeatherState.LightRain),
        ("raining",  WeatherState.LightRain),
        ("snow",     WeatherState.Snow),
        ("fog",      WeatherState.Fog),
        ("mist",     WeatherState.Fog),
        ("cloud",    WeatherState.Cloudy),
        ("overcast", WeatherState.Cloudy),
        ("sandstorm",WeatherState.Sandstorm),
    };

    private static readonly (string kw, TimeOfDay t)[] _todMap =
    {
        ("dawn",       TimeOfDay.Dawn),
        ("morning",    TimeOfDay.Morning),
        ("noon",       TimeOfDay.Noon),
        ("afternoon",  TimeOfDay.Afternoon),
        ("golden hour",TimeOfDay.GoldenHour),
        ("sunset",     TimeOfDay.GoldenHour),
        ("evening",    TimeOfDay.Dusk),
        ("dusk",       TimeOfDay.Dusk),
        ("midnight",   TimeOfDay.Midnight),
        ("night",      TimeOfDay.Night),
    };

    private static readonly (string kw, EmotionTag e)[] _emotionMap =
    {
        ("joy",     EmotionTag.Joy),
        ("happy",   EmotionTag.Joy),
        ("laugh",   EmotionTag.Joy),
        ("grief",   EmotionTag.Grief),
        ("sad",     EmotionTag.Grief),
        ("cry",     EmotionTag.Grief),
        ("anger",   EmotionTag.Anger),
        ("rage",    EmotionTag.Anger),
        ("fear",    EmotionTag.Fear),
        ("afraid",  EmotionTag.Fear),
        ("tense",   EmotionTag.Tension),
        ("wonder",  EmotionTag.Wonder),
        ("awe",     EmotionTag.Wonder),
        ("calm",    EmotionTag.Calm),
        ("peace",   EmotionTag.Calm),
        ("hope",    EmotionTag.Hope),
        ("triumph", EmotionTag.Triumph),
        ("devotion",EmotionTag.Devotion),
        ("pray",    EmotionTag.Devotion),
    };

    private static readonly (string kw, string terrain)[] _terrainMap =
    {
        ("forest",   "forest"),
        ("jungle",   "forest"),
        ("river",    "riverbank"),
        ("mountain", "mountain"),
        ("temple",   "temple"),
        ("village",  "village"),
        ("city",     "urban"),
        ("desert",   "desert"),
        ("field",    "field"),
        ("farm",     "farmland"),
    };

    private static readonly Regex _tokenRx = new(@"[a-zA-Z][a-zA-Z']+", RegexOptions.Compiled);

    // Capitalized openers that should never be treated as proper-noun characters.
    private static readonly HashSet<string> _openerStop = new(StringComparer.OrdinalIgnoreCase)
    {
        "The","A","An","In","On","At","But","And","Or","Suddenly","Then","Now","If","When",
        "Where","How","What","Why","He","She","They","It","This","That","Here","There",
        "Afterward","After","Before","Later","Meanwhile","Inside","Outside","Above","Below",
        "Farmer" // descriptor, not a proper noun
    };

    public ReasoningLayer Reason(ScriptLayer script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var perScene = new Dictionary<string, SceneReasoning>(StringComparer.Ordinal);

        foreach (var scene in script.Scenes)
        {
            var text = scene.Text ?? "";
            var lower = text.ToLowerInvariant();

            // ── Entities ─────────────────────────────────────────────────────
            // Capitalized tokens that are not common sentence-openers/descriptors.
            var entities = new List<Entity>();
            var tokens = _tokenRx.Matches(text).Select(m => m.Value).ToArray();
            foreach (var t in tokens)
            {
                if (t.Length < 3) continue;
                if (!char.IsUpper(t[0])) continue;
                if (!t.All(char.IsLetter)) continue;
                if (_openerStop.Contains(t)) continue;

                var id = $"{scene.Id}:char:{t.ToLowerInvariant()}";
                if (!entities.Any(e => e.Id == id))
                    entities.Add(new Entity(id, "character", t));
            }

            // Verbs — tokenise lowercase, keep those known to the ontology (order-preserving).
            var verbs = new List<VerbEvent>();
            var seenVerb = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int verbIdx = 0;
            double perVerbDur = scene.DurationSec > 0 && tokens.Length > 0
                ? scene.DurationSec / Math.Max(1, tokens.Length)
                : 0.5;
            foreach (var raw in tokens)
            {
                var v = raw.ToLowerInvariant();
                if (!_verbs.KnownVerbs.Contains(v) || !seenVerb.Add(v)) continue;
                var profile = _verbs.Resolve(v);
                verbs.Add(new VerbEvent(
                    EntityId: entities.FirstOrDefault()?.Id ?? $"{scene.Id}:actor",
                    Verb: v,
                    StartSec: scene.StartSec + verbIdx * perVerbDur,
                    DurationSec: perVerbDur,
                    EasingHint: profile.Easing));
                verbIdx++;
            }

            // Environment / terrain
            var terrain = _terrainMap.FirstOrDefault(m => lower.Contains(m.kw)).terrain ?? "unspecified";
            var environment = terrain == "unspecified" ? "generic_outdoor" : terrain;

            // Weather / TimeOfDay / dominant emotion
            var weather = _weatherMap.FirstOrDefault(m => lower.Contains(m.kw)).w; // Clear by default
            var tod = _todMap.FirstOrDefault(m => lower.Contains(m.kw)).t;
            var dominant = _emotionMap.FirstOrDefault(m => lower.Contains(m.kw)).e;

            // Movement intensity = max over verbs (Still < Subtle < Moderate < Vigorous < Extreme).
            var movement = verbs.Count == 0
                ? MovementIntensity.Still
                : verbs.Select(v => _verbs.Resolve(v.Verb).Intensity)
                       .Aggregate(MovementIntensity.Still, (a, b) => (MovementIntensity)Math.Max((int)a, (int)b));

            var requiresInteraction = verbs.Any(v => _verbs.Resolve(v.Verb).RequiresInteraction);
            var requiresPhysics     = verbs.Any(v => _verbs.Resolve(v.Verb).RequiresPhysics)
                                   || weather is WeatherState.LightRain or WeatherState.HeavyRain
                                              or WeatherState.Storm or WeatherState.Snow;

            perScene[scene.Id] = new SceneReasoning(
                Entities: entities,
                Verbs: verbs,
                Environment: environment,
                Terrain: terrain,
                Weather: weather,
                TimeOfDay: tod,
                DominantEmotion: dominant,
                Movement: movement,
                RequiresInteraction: requiresInteraction,
                RequiresPhysics: requiresPhysics);
        }

        return new ReasoningLayer(perScene);
    }
}
