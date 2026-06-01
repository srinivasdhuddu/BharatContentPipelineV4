namespace SharedLibrary.Enums;

// ─── World-model enums (V3.1) ────────────────────────────────────────────────
// Kept as a small, stable, string-serializable vocabulary. Additions are OK;
// renames/removals require a WorldState schema version bump.

public enum MovementIntensity
{
    Still = 0,
    Subtle = 1,
    Moderate = 2,
    Vigorous = 3,
    Extreme = 4
}

public enum WeatherState
{
    Clear = 0,
    Cloudy = 1,
    LightRain = 2,
    HeavyRain = 3,
    Storm = 4,
    Fog = 5,
    Snow = 6,
    Sandstorm = 7,
    Wet = 8   // residue state — after rain
}

public enum TimeOfDay
{
    Dawn = 0,
    Morning = 1,
    Noon = 2,
    Afternoon = 3,
    GoldenHour = 4,
    Dusk = 5,
    Night = 6,
    Midnight = 7
}

public enum EmotionTag
{
    Neutral = 0,
    Joy = 1,
    Calm = 2,
    Hope = 3,
    Tension = 4,
    Fear = 5,
    Grief = 6,
    Anger = 7,
    Triumph = 8,
    Devotion = 9,
    Wonder = 10
}

public enum TransitionHint
{
    Cut = 0,
    Dissolve = 1,
    Fade = 2,
    MatchCut = 3,
    WhipPan = 4,
    WeatherBridge = 5
}
