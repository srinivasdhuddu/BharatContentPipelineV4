# I-3 — Nativity Voice Router  `[PROPOSED]`

> **One-line:** Per-scene voice selection from the cultural_lane stack — auto-picks Tamil temple priest in Madurai, Chettinad grandmother in Chettinad, Ethan's English elsewhere.
> **Namespace:** `cinema.dial.voice.router`
> **Status:** Paper-lock.

## Why
Film #1 is a journey film. Voice authenticity per location is the difference between "tourist video" and "civilizational document." A single global voice kills the soul. A free-for-all kills determinism.

## What — input
```text
SceneVoiceRequest:
  scene_id: chettinad-grandmother-lunch
  cultural_lane_stack: [ "te-IN-classical", "ta-IN-village", "en-US-traveler" ]
  speaker_role: native-elder-female  // narrator | ethan | native-* | crowd
  emotion: calm-warm-teaching
  language_hint: ta-IN
```

## What — output
```text
VoicePick:
  voice_id: ta-IN-village-female-elder-01
  language: ta-IN
  fallback_chain: [ ta-IN-temple-female-elder-01, te-IN-classical-female-01 ]
  subtitle_locale: en-US
  reason: cinema.dial.voice.router|native-pick:ta-IN-village-female-elder-01
```

## Routing rules (deterministic)
1. If `speaker_role == narrator` → always `te-IN-classical` male (F1 lock).
2. If `speaker_role == ethan` → always `en-US-traveler` male warm.
3. If `speaker_role == native-*`:
   - Pick first lane in stack matching the location's primary language.
   - Match age + gender role.
   - On miss, fall back along `cultural_lane_stack` in order.
4. Tie-break by `SeedService` (same scene + seed → same voice forever).

## Voice catalog (F1 minimum — 6 voices)
| Role | Voice ID | Notes |
|------|----------|-------|
| narrator-te | te-IN-classical-male-poet-01 | drives all narrator beats |
| ethan-en | en-US-traveler-male-warm-01 | drives all Ethan diegetic |
| temple-priest | ta-IN-temple-male-elder-01 | Madurai S4 |
| village-grandmother | ta-IN-village-female-elder-01 | Chettinad S5 |
| auto-driver | ta-IN-urban-male-mid-01 | Chennai S1 |
| stone-carver | ta-IN-village-male-elder-02 | Mahabalipuram S2 |

## Open
- Stack provider — ElevenLabs (cost) vs Coqui XTTS-v2 local (free, lower quality) vs Sarvam Indic?
- Crowd ambience — synth or field-recorded library?
- IP — voice cloning of any real person **forbidden** by law of charter.

## Acceptance test (paper)
- Same scene + same seed → same voice_id. Always.
- Move scene from `ta-IN-village` to `te-IN-classical` lane → village grandmother becomes Telugu equivalent automatically.
- Missing voice → reason `cinema.dial.voice.router|catalog-gap:<role>` + halt (do not silently substitute).
