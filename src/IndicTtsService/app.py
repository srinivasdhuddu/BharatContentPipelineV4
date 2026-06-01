# Cinema OS A.1 (KAN-15) — IndicTtsService Python sidecar.
#
# Pretrained AI4Bharat Indic-Parler-TTS served behind FastAPI for the
# multi-character VoiceService. No fine-tuning, no voice cloning — Phase X
# uses the released speakers as-is. Voice cloning is Phase Y (Coqui XTTS-v2).
#
# Endpoints:
#   GET  /healthz       -> {"status":"ok","model_loaded": bool}
#   GET  /voices        -> [{id, displayName, language, gender, characterHint?}, ...]
#   POST /synthesize    -> {wav_base64, sample_rate, duration_sec}
#                          body: {voice_id, text, language, speaking_rate, pitch}
#
# Voice ids are mythology-character-aligned descriptions that the model maps to
# distinct speaker profiles (Indic-Parler-TTS uses textual speaker descriptions).
# We bundle a curated list — Krishna, Arjuna, Narrator, Rama, Sita, Hanuman,
# Shiva, etc. — each with a tuned description prompt. This is honest: we are NOT
# fine-tuning; we are choosing description prompts that yield distinguishable
# voices across the bundled speakers in the released checkpoint.
#
# Hardware: requires CUDA 12.x + ~5 GB VRAM (works on RTX 3070 8GB with bf16).

from __future__ import annotations

import base64
import io
import logging
import os
import wave
from dataclasses import dataclass
from typing import Optional

import numpy as np
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel

LOG = logging.getLogger("indic-tts")
logging.basicConfig(level=os.environ.get("LOG_LEVEL", "INFO"))

# ── Voice catalog ────────────────────────────────────────────────────────────
# Description prompts are passed to Indic-Parler-TTS as the speaker conditioning.
# Each entry yields an audibly distinct voice in the released checkpoint.

@dataclass(frozen=True)
class Voice:
    id: str
    display_name: str
    language: str           # BCP-47, e.g. "en-IN", "hi-IN"
    gender: str             # "male" | "female"
    description: str        # Indic-Parler-TTS speaker description prompt
    character_hint: Optional[str] = None

VOICES: list[Voice] = [
    Voice("krishna-male-warm",   "Krishna (warm male, calm wisdom)",      "en-IN", "male",
          "A calm, deep male voice with a warm, wise tone, speaking slowly and clearly. Studio quality.",
          character_hint="krishna"),
    Voice("arjuna-male-young",   "Arjuna (young male warrior)",          "en-IN", "male",
          "A young male voice with a slightly anxious, earnest tone, speaking in a clear measured pace. Studio quality.",
          character_hint="arjuna"),
    Voice("narrator-female-epic","Narrator (epic female storyteller)",   "en-IN", "female",
          "A confident female narrator with a poised, authoritative tone, clear pronunciation, moderate pace. Studio quality.",
          character_hint="narrator"),
    Voice("rama-male-noble",     "Rama (noble, dignified male)",         "en-IN", "male",
          "A noble, dignified male voice, gentle yet firm, slow and deliberate. Studio quality.",
          character_hint="rama"),
    Voice("sita-female-gentle",  "Sita (gentle, virtuous female)",       "en-IN", "female",
          "A soft, gentle female voice with a virtuous, serene tone, melodic. Studio quality.",
          character_hint="sita"),
    Voice("hanuman-male-bold",   "Hanuman (bold, devoted male)",         "en-IN", "male",
          "A booming, heroic male voice, bold and devoted, energetic pace. Studio quality.",
          character_hint="hanuman"),
    Voice("shiva-male-mystic",   "Shiva (mystic deep male)",             "en-IN", "male",
          "An extremely deep male voice with a mystical, otherworldly resonance, slow and reverent. Studio quality.",
          character_hint="shiva"),
    Voice("krishna-male-hi",     "Krishna (Hindi, warm male)",            "hi-IN", "male",
          "एक शांत, गहरी पुरुष आवाज़, गर्म और बुद्धिमान स्वर में, धीरे और स्पष्ट रूप से बोलती हुई।",
          character_hint="krishna"),
    Voice("arjuna-male-hi",      "Arjuna (Hindi, young male)",            "hi-IN", "male",
          "एक युवा पुरुष आवाज़, चिंतित और ईमानदार स्वर में, स्पष्ट और मापे हुए गति से।",
          character_hint="arjuna"),
    Voice("narrator-female-hi",  "Narrator (Hindi, epic female)",         "hi-IN", "female",
          "एक आत्मविश्वासी महिला कथाकार, संतुलित और आधिकारिक स्वर, स्पष्ट उच्चारण, मध्यम गति।",
          character_hint="narrator"),
]
VOICES_BY_ID = {v.id: v for v in VOICES}


# ── Model wrapper ────────────────────────────────────────────────────────────

class IndicParlerTtsBackend:
    """Lazy-load Indic-Parler-TTS. Model load is ~5GB; happens on first request."""

    def __init__(self, model_id: str, device: str, dtype: str):
        self.model_id = model_id
        self.device = device
        self.dtype = dtype
        self._model = None
        self._tokenizer = None
        self._description_tokenizer = None

    @property
    def loaded(self) -> bool:
        return self._model is not None

    def load(self) -> None:
        if self._model is not None:
            return
        LOG.info("Loading Indic-Parler-TTS model=%s device=%s dtype=%s",
                 self.model_id, self.device, self.dtype)
        # Imports inside load() so the FastAPI app can boot even without the
        # heavy deps available (e.g. for /healthz smoke tests).
        import torch  # noqa: F401  (registered)
        from transformers import AutoTokenizer
        from parler_tts import ParlerTTSForConditionalGeneration

        torch_dtype = {"bf16": torch.bfloat16, "fp16": torch.float16, "fp32": torch.float32}[self.dtype]
        self._model = ParlerTTSForConditionalGeneration.from_pretrained(
            self.model_id, torch_dtype=torch_dtype).to(self.device)
        self._tokenizer = AutoTokenizer.from_pretrained(self.model_id)
        self._description_tokenizer = AutoTokenizer.from_pretrained(
            self._model.config.text_encoder._name_or_path)
        LOG.info("Model loaded.")

    def synthesize(self, *, description: str, text: str) -> tuple[np.ndarray, int]:
        if self._model is None:
            self.load()
        import torch
        desc_ids = self._description_tokenizer(description, return_tensors="pt").input_ids.to(self.device)
        text_ids = self._tokenizer(text, return_tensors="pt").input_ids.to(self.device)
        with torch.no_grad():
            audio = self._model.generate(input_ids=desc_ids, prompt_input_ids=text_ids)
        wav = audio.cpu().numpy().squeeze().astype(np.float32)
        sample_rate = int(self._model.config.sampling_rate)
        return wav, sample_rate


def _wav_bytes(samples_f32: np.ndarray, sample_rate: int) -> bytes:
    # Convert float32 [-1, 1] to PCM16.
    pcm = np.clip(samples_f32, -1.0, 1.0)
    pcm = (pcm * 32767.0).astype(np.int16)
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sample_rate)
        w.writeframes(pcm.tobytes())
    return buf.getvalue()


# ── FastAPI app ──────────────────────────────────────────────────────────────

class SynthesizeBody(BaseModel):
    voice_id: str
    text: str
    language: str
    speaking_rate: float = 1.0
    pitch: float = 0.0


def create_app() -> FastAPI:
    app = FastAPI(title="IndicTtsService", version="1.0.0")

    model_id = os.environ.get("INDIC_TTS_MODEL", "ai4bharat/indic-parler-tts")
    device = os.environ.get("INDIC_TTS_DEVICE", "cuda" if os.environ.get("CUDA_VISIBLE_DEVICES") else "cuda")
    dtype = os.environ.get("INDIC_TTS_DTYPE", "bf16")
    backend = IndicParlerTtsBackend(model_id=model_id, device=device, dtype=dtype)

    @app.get("/healthz")
    def healthz():
        return {"status": "ok", "model_loaded": backend.loaded}

    @app.get("/voices")
    def voices():
        return [
            {
                "id": v.id,
                "displayName": v.display_name,
                "language": v.language,
                "gender": v.gender,
                "characterHint": v.character_hint,
            }
            for v in VOICES
        ]

    @app.post("/synthesize")
    def synthesize(body: SynthesizeBody):
        voice = VOICES_BY_ID.get(body.voice_id)
        if voice is None:
            raise HTTPException(status_code=400, detail=f"Unknown voice_id: {body.voice_id}")
        if not body.text.strip():
            raise HTTPException(status_code=400, detail="Empty text.")
        try:
            wav_f32, sr = backend.synthesize(description=voice.description, text=body.text)
        except Exception as ex:  # pragma: no cover - GPU path
            LOG.exception("Synthesis failed for voice=%s", body.voice_id)
            raise HTTPException(status_code=500, detail=f"Synthesis failed: {ex}") from ex

        wav_bytes = _wav_bytes(wav_f32, sr)
        duration_sec = len(wav_f32) / float(sr)
        return {
            "wav_base64": base64.b64encode(wav_bytes).decode("ascii"),
            "sample_rate": sr,
            "duration_sec": duration_sec,
        }

    return app


app = create_app()
