// Bharat Master P0c — Pillar IV ECI · EmotionAxis sealed enum.
//
// Audit Section 9.3 truthful note: the audit claims this enum is
// "already" a sealed enum. In fact it did not exist on disk — this
// file lands it for the first time (Lock-Practice Charter rule #12).
//
// EmotionAxis is the typed input surface for both:
//   * cinema.eci.environment   (this commit — EnvironmentReactionResolver)
//   * cinema.eci.lighting      (future)
//   * cinema.eci.pacing        (future)
//   * cinema.eci.music         (future)
//
// Axis values follow Pillar IV's eight-state classical-rasa convention
// (audit §2.4 + Master Plan §299-318). Keep the order stable — the
// physical resolver tables in EnvironmentReactionResolver depend on it.

namespace CinemaOS.Eci;

public enum EmotionAxis
{
    /// <summary>Shanta — peaceful, contemplative, dawn-river default.</summary>
    Calm = 0,

    /// <summary>Karuna — sorrow, compassion, rain / low-key warm.</summary>
    Sorrow = 1,

    /// <summary>Hasya — joy, lightness, particle sparkle.</summary>
    Joy = 2,

    /// <summary>Shringara — love, warmth, golden hour.</summary>
    Love = 3,

    /// <summary>Bhayanaka — fear, tension, wind rises, sky darkens.</summary>
    Fear = 4,

    /// <summary>Adbhuta — wonder, awe, divine glare bloom.</summary>
    Wonder = 5,

    /// <summary>Veera — courage, heroic, banner-flag wind.</summary>
    Courage = 6,

    /// <summary>Raudra — fury, dust storms, fire, camera-shake.</summary>
    Fury = 7,
}
