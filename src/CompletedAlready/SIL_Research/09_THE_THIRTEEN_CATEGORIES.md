# 09 — The Thirteen Categories · Per-Category Invention Vocabulary

> Each of T1..T13 has different "no way in the world to solve" problems and demands different invention vocabulary. This file maps it.

Source: your locked taxonomy from `RealCinemaOS_MasterPlanV2_AmendmentReview.extracted.txt` + `15_PCDU_AIM_ROADMAP.md`.

---

## The 13 categories (locked)

| ID | Category | Brother's note |
|----|----------|----------------|
| T1 | News short-form | |
| T2 | Devotional | |
| T3 | Motivational | |
| T4 | Long-form storytelling | |
| T5 | Podcast visualiser | |
| T6 | Historical documentary | |
| T7 | Krishna–Arjuna mythology hero | |
| T8 | Kids runtime cinema | |
| T9 | Explainer | |
| T10 | Filler cinematic | |
| T11 | B-roll cinematic | |
| T12 | Dream / hallucination cinematic | |
| T13 | Hero-shot realism | |

Multiplied by 17 nativity lanes = 221 cinematic realities. SIL must handle all 221 deterministically.

---

## Per-category invention vocabulary

### T1 — News short-form
**Hard problem nobody solved:** *making news feel urgent without lying.*

| SIL channel | Vocabulary signature |
|-------------|---------------------|
| ET dominant axes | `anticipation`, `resolve` (low `awe`, near-zero `grief`) |
| AP behaviour | Wells on text overlays + reference images. High top-down weight. |
| SVL tokens | `whip_pan_to_data`, `lower_third_lock`, `desat_factual_grade`, `cut_on_sentence_boundary` |
| SR signature | High silence-density during data callouts (give numbers room); very low tempo bend (no melodrama). |
| Forbidden tokens | `cold_cast_200K`, `divine_halo_*`, anything melodramatic. |

### T2 — Devotional
**Hard problem nobody solved:** *making the divine feel embodied, not kitsch.*

| Channel | Vocabulary |
|---------|------------|
| ET | `awe` dominant, slow decay (`λ_awe` 30% lower than baseline). `resolve` secondary. |
| AP | Wells on deity face + light-source. Halos draw attention via gradient. |
| SVL | `divine_halo_4500K`, `dust_motes_god_ray`, `incense_volumetric`, `bgm_recede_to_drone`, `sitar_pluck_anti_climax`, `gold_devotional_lift` |
| SR | LONG silence pools (mid-scene 2-4s). Tempo bend high (devotional time stretches). |
| Forbidden | `whip_pan_*`, `handheld_shake_amp_high`, `cold_cast_200K`. |

### T3 — Motivational
**Hard problem:** *making "you can do it" not feel cheap.*

| Channel | Vocabulary |
|---------|------------|
| ET | `resolve` climbing; `fear` early then drops; `awe` late. |
| AP | Lead-look on eye → goal → eye. Three-act attention arc. |
| SVL | `slow_push_into_eye`, `golden_hour_warm`, `bgm_swell_lock_to_step`, `frame_within_frame_destiny` |
| SR | Crescendo rhythm — silence-density drops over scene. |
| Forbidden | Tokens that ironise (`anti_climax_*`). |

### T4 — Long-form storytelling
**Hard problem:** *25 min of consistent characters in a non-repetitive arc.*

| Channel | Vocabulary |
|---------|------------|
| ET | All 5 axes used. Long-tail decays (`λ × 0.7`). |
| AP | Inter-scene well-handoff plans (well in scene N predicts well in scene N+1). |
| SVL | Broad selection; cliché_tax aggressively enforced. |
| SR | Inter-scene rhythm grammar most important here (file 06). Three breath pools across runtime. |
| Forbidden | None hard; the long arc forbids over-use via cliché_tax. |

### T5 — Podcast visualiser
**Hard problem:** *not boring, not distracting from voice.*

| Channel | Vocabulary |
|---------|------------|
| ET | Low magnitude across all axes. Subtle. |
| AP | Wells on speaker face + occasional B-roll cutaway. |
| SVL | `subtle_parallax_layer`, `audio_waveform_glow`, `cut_to_b_roll_on_emphasis`, `eye_drift_pattern_calm` |
| SR | Tempo locked to voice cadence; silence windows only at speech-natural pauses. |
| Forbidden | High-motion tokens, anything that competes with voice. |

### T6 — Historical documentary
**Hard problem:** *evoking past without faking pixels.*

| Channel | Vocabulary |
|---------|------------|
| ET | `awe` + `grief` weighted (memory pull). |
| AP | Wells on artifacts (maps, photos, objects). |
| SVL | `archival_grain_25fps_judder`, `slow_pan_over_still`, `bronze_temple_grade`, `dust_in_light_beam`, `text_overlay_period_typeface` |
| SR | Held silences after data revelations. Reflective tempo. |
| Forbidden | Photorealistic "recreation" tokens; documentary integrity > illusion. |

### T7 — Krishna–Arjuna mythology hero
**Hard problem:** *the divine and the human in one frame, both true.*

This is the deepest one. SIL gives T7 the richest vocabulary.

| Channel | Vocabulary |
|---------|------------|
| ET | All 5 axes peak. `awe` and `fear` co-rise. `resolve` arc spans scene. |
| AP | Two-well shots (deity + hero) with rival_delta deliberately small — the eye contested. |
| SVL | `divine_halo_4500K`, `dual_well_contested`, `chakra_glow_pulse`, `mudra_assertion_namaste`, `chariot_motion_judder`, `arrow_release_audio_lead`, `dust_battlefield_volumetric`, `breath_lock_pranayama`, `bronze_kurukshetra_grade` |
| SR | Battlefield rhythm — variable. Holy moments slow. Action moments fast. Inter-scene contrast intentional. |
| Nativity | N2 Telugu devotional adds Carnatic phrasing locks; N7 English secular dampens divine-halo intensity 0.4×. |
| Forbidden | `whip_pan_to_data`, anything anachronistic (lower-thirds, modern UI). |

### T8 — Kids runtime cinema
**Hard problem:** *no fear residue; wonder without manipulation.*

| Channel | Vocabulary |
|---------|------------|
| ET | `fear` capped at 0.4 (PolicyKernel hard constraint). `anticipation` and `awe` dominant. |
| AP | Wells big and obvious. Lead-look minimal (kids cannot predict). |
| SVL | `eye_well_no_tear`, `bloom_plus_20`, `fov_widen_5deg_wonder`, `pastel_palette_lift`, `bgm_lift_minor_to_major` |
| SR | Frequent micro-silences (kids breathe with the screen). No tempo bend > 1.1. |
| Forbidden | `cold_cast_*`, `silence_window > 1500ms`, `time_bend > 1.2`, `grief_*` tokens. |

### T9 — Explainer
**Hard problem:** *clarity without dullness.*

| Channel | Vocabulary |
|---------|------------|
| ET | Low all axes; small `curiosityGradient` peaks at concept reveals. |
| AP | Wells on diagram parts in sequence. |
| SVL | `arrow_overlay_animate`, `diagram_part_reveal`, `cut_to_callout`, `pace_to_voice_emphasis` |
| SR | Tempo locked to narration; silence between concept blocks. |
| Forbidden | Emotional manipulation tokens. |

### T10 — Filler cinematic
**Hard problem:** *no story, must still be cinema.*

This is the one your message highlighted, brother:

> *"there will be no story in the scene but will be required some inventions where screen play and magics can be filled to make scene can dive to the story can be justified finally etc"*

| Channel | Vocabulary |
|---------|------------|
| ET | Synthetic curve based on inter-scene rhythm needs from neighbouring scenes. SR drives ET (reverse polarity!) — *the arc demands a feeling, SIL invents it.* |
| AP | Wells on environmental motion (wind, water, light shift, fog drift). |
| SVL | `fog_drift_low`, `light_shift_dawn_to_day`, `wind_in_leaves_dappled`, `breath_of_room_audio`, `slow_pan_no_subject`, `cloud_shadow_pass` |
| SR | This is where SR shines most — every cue is rhythm. |
| Forbidden | Story-implying tokens (eye-line, gesture cues). |

T10 is **SIL's purest expression**. No story → SIL invents 100% of the cinema.

### T11 — B-roll cinematic
**Hard problem:** *attention-anchoring without distraction from primary content.*

| Channel | Vocabulary |
|---------|------------|
| ET | Very low magnitude; serves another shot. |
| AP | Single broad well; soft. |
| SVL | `texture_macro_close`, `slow_orbit_object`, `light_play_specular`, `depth_gradient_soft` |
| SR | Rhythm subordinated to primary cut points. |

### T12 — Dream / hallucination cinematic
**Hard problem:** *unreality that still grips.*

| Channel | Vocabulary |
|---------|------------|
| ET | High `anticipation`, mid `awe`, micro-fluctuations amp boosted (η_a × 3). |
| AP | Wells drift unpredictably; multiple weak wells, no clear winner. |
| SVL | `dream_overlay_double_exposure`, `fov_breathe_oscillate`, `audio_pitch_drift`, `colour_phase_shift`, `motion_blur_ghost_trail`, `prism_bloom` |
| SR | Tempo bend oscillates ±0.2; many micro-silences. |
| Forbidden | Strict-continuity tokens (180° lock can be deliberately broken with `rule_break_intent`). |

### T13 — Hero-shot realism
**Hard problem:** *photoreal grit on owned 3D, without illusion of human capture.*

| Channel | Vocabulary |
|---------|------------|
| ET | `fear` + `resolve` paired. `awe` selective. |
| AP | Tight wells; high $E(t)$ multiplier (emotion contracts attention hard). |
| SVL | `knuckle_dolly_in`, `cold_cast_200K`, `rim_light_jaw_warm_3500K`, `practical_light_sourced`, `lens_aberration_micro`, `breath_lock`, `silence_lead_800ms`, `handheld_shake_amp_low` |
| SR | Heavy silence-density; tempo bends at body-crosses-world moments. |
| Nativity | N7 English secular adds noir-greys; N2 Telugu devotional adds gold-rim. |
| Forbidden | `divine_halo_*` (T13 stays grounded). |

---

## The matrix payoff

A single PCDU graph rendered through T1 vs T7 vs T13 produces three radically different cinemas — *because SIL's selection algorithm draws from completely different sub-dictionaries even when the scene PCDU is identical*. That is "one universe, many realities," made concrete.

Continue to file 10.
