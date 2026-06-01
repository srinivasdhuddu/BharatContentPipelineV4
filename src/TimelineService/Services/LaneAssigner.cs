using SharedLibrary.RenderIR;

namespace TimelineService.Services;

// CL.7 — Lanes constants moved to SharedLibrary.RenderIR.Lanes (next to RenderIRCompiler).
// Reference via `using SharedLibrary.RenderIR;` then `Lanes.Music` etc.

public interface ILaneAssigner
{
    /// <summary>Picks a lane for an asset based on its category + tags.</summary>
    int Assign(string category, IReadOnlyList<string>? tags);
}

public sealed class DefaultLaneAssigner : ILaneAssigner
{
    public int Assign(string category, IReadOnlyList<string>? tags)
    {
        var cat = (category ?? "").ToLowerInvariant();
        var tagSet = (tags ?? Array.Empty<string>())
            .Select(t => t?.ToLowerInvariant() ?? "")
            .ToHashSet();

        // Weather sprites live on their own residue lane, even though their
        // category is "sprite" — this keeps rain/snow/fog above environment but
        // behind characters.
        if (tagSet.Contains("weather") || IsWeatherTag(tagSet)) return Lanes.WeatherResidue;

        return cat switch
        {
            "voice" or "narration"                    => Lanes.Voice,
            "music"                                   => Lanes.Music,
            "sfx" or "audio"                          => Lanes.Sfx,
            "caption" or "subtitle"                   => Lanes.Captions,
            "fx" or "effect"                          => Lanes.Fx,
            "character" or "sprite"                   => Lanes.Characters,
            "prop"                                    => Lanes.Props,
            "environment" or "background" or "image"  =>
                tagSet.Contains("sky") || tagSet.Contains("bg") ? Lanes.SkyBg : Lanes.Midground,
            _                                         => Lanes.Midground
        };
    }

    private static bool IsWeatherTag(HashSet<string> tags) =>
        tags.Contains("lightrain") || tags.Contains("heavyrain") ||
        tags.Contains("storm")     || tags.Contains("fog")       ||
        tags.Contains("snow")      || tags.Contains("sandstorm");
}
