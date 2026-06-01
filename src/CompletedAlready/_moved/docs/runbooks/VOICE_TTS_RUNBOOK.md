# Voice / TTS Runbook — 11-Language Pipeline

*Phase 1 prelaunch sub-item P1.11 — Real Telugu TTS provider
(generalised to all 11 canonical languages).*
*Reason-trace Ns: `cinema.prelaunch.tts`.*

> **Scope.** This runbook covers the **11 languages** in the
> `SharedLibrary.Enums.Language` enum: English, Hindi, Telugu, Tamil,
> Kannada, Malayalam, Bengali, Marathi, Gujarati, Punjabi, Odia.
> The 6 remaining `NativityLane` lanes (N11 Assamese, N13 Sanskrit,
> N14 Urdu, N15 Bhojpuri, N16 Sinhala, N17 Nepali) are **not** in
> scope here — they are deferred to a separate locked plan.

---

## Two-provider canon

The pipeline ships **two real TTS providers**, both pre-existing
(Cinema OS A.1 / KAN-15). No new interface is introduced by P1.11.

| Provider | Type | Languages | Auth | Cost | Voices |
|----------|------|-----------|------|------|--------|
| **Sarvam AI** (`SarvamVoiceProvider`) | Cloud, paid | All 11 | `SARVAM_API_KEY` | Per-character | Female-only: arya, anushka, manisha, vidya. Male (Hindi only): abhilash, karun, hitesh. |
| **AI4Bharat Indic-TTS** (`IndicTtsVoiceProvider`) | Local GPU sidecar | All 11 (Indic-Parler-TTS) | Sidecar `Services:IndicTts` (default `http://indicttsservice:8080`) | Free (runs on prod GPU) | Multi-character: Krishna / Arjuna / Narrator etc, configurable in sidecar `/voices`. |

Both register as `IVoiceProvider` and resolve by id (`"sarvam"` /
`"indic-tts"`) via `IVoiceProviderRegistry`. The synthesizer picks
per character at job-bind time. There is no silent fallback —
`IndicTtsVoiceProvider.IsAvailable` probes `/healthz` at first
access and surfaces `false` honestly when the sidecar is down;
callers must explicitly dispatch to the Sarvam adapter.

---

## Language coverage matrix (locked, signed via `TtsCoverageReceipt`)

| Language | ISO 639-1 | Sarvam speaker | Sarvam code | IndicTts code |
|----------|-----------|----------------|-------------|---------------|
| English   | en | arya     | en-IN | eng |
| Hindi     | hi | abhilash | hi-IN | hin |
| Telugu    | te | vidya    | te-IN | tel |
| Tamil     | ta | manisha  | ta-IN | tam |
| Kannada   | kn | arya     | kn-IN | kan |
| Malayalam | ml | vidya    | ml-IN | mal |
| Bengali   | bn | anushka  | bn-IN | ben |
| Marathi   | mr | manisha  | mr-IN | mar |
| Gujarati  | gu | arya     | gu-IN | guj |
| Punjabi   | pa | anushka  | pa-IN | pan |
| Odia      | or | manisha  | od-IN | ori |

> **Telugu** specifically uses Sarvam speaker `vidya` at `te-IN`
> (charter-pinned in `SarvamVoiceService.IndicLanguageVoices` +
> `SarvamLanguageCodes`).
>
> **Odia** uses Sarvam's `"od-IN"` code, not the ISO-correct
> `"or-IN"` — Sarvam-specific quirk locked in code + tested.

---

## Operator wiring checklist

1. **Sarvam API key** — set `SARVAM_API_KEY` in the prod environment
   (the env-file consumed by `voiceservice` in `docker-compose.yml`).
   Without it `VoiceService` fails fast at startup with
   `"SARVAM_API_KEY is not configured."`.
2. **IndicTts sidecar** — `docker compose up indicttsservice`. The
   `voiceservice` container has `Services__IndicTts=
   http://indicttsservice:8080` wired in `docker-compose.yml`.
   First request to the provider probes `/healthz`; failure marks
   the provider unavailable without crashing the host.
3. **Voice provider DI** — `VoiceService/Program.cs` registers both
   providers + `IVoiceProviderRegistry`. Charter lint asserts this
   wiring stays present.
4. **Per-job dispatch** — multi-speaker pipeline uses
   `FirstMovieSpeakerPresets` to map speaker key → IndicTts voice
   id (e.g. `"krishna" → "krishna-male-warm"`). Cinema OS one-shot
   single-narrator jobs default to Sarvam.
5. **Sign coverage receipt** — operator signs a
   `TtsCoverageReceipt` (schema `cinema.tts.coverage.v1`) at
   deploy time using the prod RSA triple, pinning the
   11-language matrix above. The signed receipt is the
   provenance attestation for `IsSarvamComplete() == true`.

---

## Smoke probe (real provider, live-gated)

```bash
# Sarvam (cloud) — requires SARVAM_API_KEY
curl -s -X POST http://voiceservice:8080/api/voice/synthesize \
  -H "Content-Type: application/json" \
  -d '{"text":"నమస్తే","language":"Telugu","voiceId":"vidya"}' \
  | jq '.duration, .providerId'
# expect: positive duration, "sarvam"

# IndicTts (local sidecar) — requires indicttsservice running
curl -s http://indicttsservice:8080/healthz
# expect: 200 OK
curl -s -X POST http://indicttsservice:8080/synthesize \
  -H "Content-Type: application/json" \
  -d '{"voice_id":"krishna-male-warm","text":"నమస్తే","language":"tel","speaking_rate":1.0,"pitch":0.0}' \
  | jq '.sample_rate, .duration_sec'
```

These probes are **live-only**: they call real cloud / GPU. Charter
tests use a deterministic stub provider; the real path runs only
under `RUN_REAL_RENDER=1` per the live-test exclusion filter.

---

## Honest Deferrals (truthful-verdicts vow)

1. **6 nativity lanes are NOT in scope.** N11 Assamese, N13 Sanskrit,
   N14 Urdu, N15 Bhojpuri, N16 Sinhala, N17 Nepali have neither a
   `Language` enum value nor a Sarvam mapping nor an IndicTts voice.
   They are deferred to a separate locked sub-item; pretending to
   ship them would be theatre.
2. **Voice-cloning deferred.** Coqui-XTTS / `CoquiXttsVoiceProvider`
   is named in `IVoiceProvider` doc-comments but not registered;
   shipped under Phase Y, not P1.11.
3. **Speaker quality verification is operator-side.** WAV header
   sanity (16 kHz mono RIFF, agreed duration) is unit-tested; subjective
   accent / naturalness is a musician/QA deliverable, not a code
   gate.
4. **Cost tracking is the producer's responsibility.** Sarvam calls
   record `CostEvent` via the existing COST.Bridge (P0); P1.11 does
   not re-litigate that.
