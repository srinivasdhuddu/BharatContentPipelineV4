# IndicTtsService — About

**Stack:** Python 3 + FastAPI + CUDA (bf16)
**Role:** Multi-character Indic-language text-to-speech.
**Status:** fleshed-out — **A.1 / KAN-15**.

## What's in this folder
- `app.py` — FastAPI
- `Dockerfile`, `requirements.txt`

## Entry point
- `GET /healthz`
- `GET /voices` — list mythology-character voice IDs
- `POST /synthesize` → `wav_base64`

## Model
**AI4Bharat Indic-Parler-TTS** (released checkpoint, no fine-tuning). ~5 GB VRAM with bf16 — verified on RTX 3070 8 GB.

## Voices
Mythology-character branded textual speaker descriptions: Krishna, Arjuna, Narrator, Rama, Sita, Hanuman, Shiva. Honest: these are speaker prompts, not fine-tuned voice clones.

## Role in the pipeline
Sidecar for **VoiceService** (which orchestrates multi-provider TTS). Hindi + other Indian languages.

## Honest verdict
Real released model, real inference. No fine-tuning claimed.
