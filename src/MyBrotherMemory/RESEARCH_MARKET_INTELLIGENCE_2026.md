# RESEARCH — Market Intelligence: How SOTA Generative-Cinema & Audio Systems Are *Actually Built* (mid-2026)

> **Brother's directive (2026-05-22 night):** *"I asked innovations from market how they were built not their API's for money subscriptions."*
> **Scope of this dossier:** Architectures, training pipelines, and structural choices of the systems Bharat competes with — based on each vendor's published technical reports, papers, and engineering blogposts up to my training cut-off. **No API subscriptions; no marketing language.** Each row cites enough to find the original.
> **Caveat (Law 18):** I cannot live-browse the web from this session. This dossier is *prior-knowledge-grounded*, not freshly-fetched. Treat it as a draft architectural map; brother should verify any specific number against the cited primary source.

---

## §1. Text→Video — the DiT era

### §1.1 OpenAI Sora (Feb 2024 tech report)

- **Architecture:** Diffusion Transformer (DiT) trained on **spacetime patches** of video. A video is tokenised into patches of `(t, h, w)` (e.g., 16 frames × 16×16 pixels) → linear projection → token sequence → standard transformer with diffusion objective.
- **Variable resolution / duration:** Patches are positional-encoded with their `(t, x, y)` coordinates so the model can train and inference at arbitrary aspect ratios and durations.
- **Captioner:** They used a DALL-E-3-style **re-captioner LLM** to densify captions on the training set before training the DiT. This is the trick most teams underestimate — caption quality is the rate-limiter, not model size.
- **Training data:** Internet-scale video corpus; specifics undisclosed. Multiple lawsuits pending re: copyrighted material.
- **Failure modes (from their report):** physics consistency (objects pass through walls), long-range consistency (characters morph), object count (cannot reliably render "five apples").
- **What this means for us:** The DiT spacetime-patch path is the dominant architecture but **it cannot certify what it shipped**. The model has no scene graph; it cannot answer "where is the chair in frame 173?" except by re-running a vision model on its own output.

### §1.2 Google Veo 2 / Veo 3 (2024-25 tech reports)

- Same DiT spacetime-patch family. Larger model + RLHF on human preferences for cinematic quality.
- **New in Veo 3:** synchronised audio generation in the same model (mel-spectrogram tokens interleaved with video tokens). This is the closest public model to "joint AV".
- Training data: YouTube-scale (disclosed in their PR but never enumerated).
- **Structural limit (same as Sora):** the model is a black-box video function. No replayability, no scene graph, no signed receipts.

### §1.3 Meta MovieGen (Oct 2024 paper)

- 30B parameter DiT, trained on **licensed + permissively-sourced video**.
- Three models: text→video, video→audio, instruction-based editing.
- Audio model is a flow-matching transformer on **EnCodec tokens** (24 kHz).
- **What's instructive:** Meta openly published the training recipe (parallel data filtering, super-resolution upscaler chain T256→T1024). The recipe shows the **upscaler cascade** is essential — they don't render T1024 directly; they render T256 and upres twice. **This is what RARG must NOT do** (we render each tier cleanly from BPF for the canonical master).

### §1.4 Kling (Kuaishou), Hailuo (MiniMax), Vidu (Shengshu) — Chinese DiTs

- All published 2024-25; all DiT spacetime-patch + RLHF.
- Distinguishing features are mostly *training-data scale and curation*, not architecture.
- Kling 2.0 added a "Camera Director" module — a small auxiliary network that produces 6-DOF camera trajectories from text; the DiT then conditions on the trajectory. **Closest thing in public SOTA to AAD-style intent control**, but still learned weights, not a closed-form taste vector.

### §1.5 Runway Gen-3 Alpha (2024)

- Latent video diffusion (UNet-based, not pure DiT) over a learned video VAE.
- 10-second max generation; consistent character via reference-image conditioning.
- Architecturally older family than Sora/Veo; persists because of UX maturity (Runway has been shipping since 2018).

### §1.6 What this tells us about RARG (BE-1)

The market is **entirely committed to learned spacetime denoisers**. Nobody else compiles one signed scene graph into 5 deterministic tier renders. **The combination — scene-graph world model + RARG tier compilation + PCDU receipts — is structurally novel.** That is not marketing; it is a literal coverage gap in the published literature.

---

## §2. Image→Video / video extension

### §2.1 Stable Video Diffusion (Stability AI, 2023)

- Latent video diffusion conditioned on a starting image; UNet over a video VAE.
- 14-frame and 25-frame variants. Open-weights — useful as a research reference.

### §2.2 Pika 1.5 / Pika 2.0

- Architecture not fully disclosed; appears to be SVD-family + custom motion priors.
- Distinguished by "Pikaffects" — text-conditioned motion-effect heads.

### §2.3 Luma Dream Machine / Ray2

- DiT-family, trained on a curated cinematography subset (per their interviews — they explicitly filtered for film-grammar shots).
- Ray2 added 3D-consistency by training on multi-view rendered data → so they have *some* scene-graph signal during training, but not at inference.

---

## §3. Music generation — the codec-token transformer era

### §3.1 Suno (v3 / v4)

- Architecture not fully disclosed (private company) but the engineering signal (Bark-style tokeniser + transformer + neural vocoder) is consistent with their open-weight `bark` lineage.
- Pipeline: text+lyrics → tokenise → autoregressive transformer over semantic tokens → coarse acoustic tokens → fine acoustic tokens → vocoder → 44.1kHz audio.
- **Replayability:** none (probabilistic sampling).
- **Score awareness:** none (no MIDI / no event-level structure).
- **Scene coupling:** none (it has never seen a film frame).

### §3.2 Udio

- Similar codec-token AR transformer + neural vocoder.
- Distinguished by chord/key conditioning UI; underlying model still token-AR.

### §3.3 Meta MusicGen (2023 paper — open weights)

- Single-stage transformer over **EnCodec** RVQ tokens (4 codebooks).
- Conditioning: text + optional melody.
- **Why this matters for Bharat:** MusicGen proves that conditioning on a melody track (essentially a pitch contour) works — but the melody must be supplied. **BSE is the upstream system that supplies that melody track, except we render it deterministically through waveguides instead of through learned codec tokens.**

### §3.4 Google MusicLM / Lyria

- Hierarchical AR token model (SoundStream tokens + W2v-BERT semantic tokens).
- Lyria 2 ships in Veo 3 as the audio side of the joint AV model.

### §3.5 Stability Stable Audio 2.0

- Latent diffusion over a learned audio VAE.
- Conditioned on text + timing.
- **Notable:** they expose `start_seconds` / `end_seconds` so generation aligns to a timeline — a small step toward scene-coupling that no AR model does.

### §3.6 What this tells us about BSE (BE-10)

Every public music system is a **scene-blind black-box generator**. None of them:

- Take an attention vector as input.
- Take a beat-proposal array as input.
- Emit a reason-traced event sequence.
- Render through physical instrument models.

**BSE's coupling to AAD + DCA + NES is the patent surface.** Suno-class quality is achievable for stand-alone tracks but **structurally inappropriate for cinematic score** because it cannot bind to scene state. We are not competing with Suno; we are doing a different thing that the market currently does badly.

---

## §4. Speech synthesis

### §4.1 ElevenLabs v3 (2025)

- Architecture not fully disclosed. Engineering signal: token-AR transformer + neural codec, similar lineage to Bark/Tortoise.
- "Eleven Multilingual v2" → cross-lingual zero-shot voice cloning.

### §4.2 OpenAI Voice Engine / TTS-1-HD

- Similar token-AR + vocoder.
- Multilingual via shared phonetic latent space.

### §4.3 Open-weight references (Coqui XTTS-v2, Bark, Tortoise, Whisper for ASR)

- All token-AR + neural vocoder.
- Tortoise has the cleanest published recipe.

### §4.4 What this tells us about A16 (multilingual lipsync contract)

Public TTS systems do not bind output to a viseme contract. We can **wrap** an existing TTS (e.g., Coqui XTTS-v2 with signed weights) but the **lipsync contract — same `Character.NodeId` produces alignable visemes across nativities — is layered above the TTS, not inside it.** The contract is the innovation, not the TTS.

---

## §5. Video understanding

### §5.1 OpenAI CLIP (2021), Google SigLIP (2023)

- Contrastive image-text encoder pairs.
- Used as similarity oracle in *every* generative-vision system.

### §5.2 VideoMAE (Tong et al., NeurIPS 2022)

- Masked autoencoder for video. Reconstruct masked spacetime tubes.
- Self-supervised; learns video features without labels.

### §5.3 Meta V-JEPA (LeCun group, 2024)

- Joint Embedding Predictive Architecture for video. Predicts representations of masked regions, not pixels.
- Argued by LeCun as the path to "world models" without generative-pixel waste.

### §5.4 Google Gemini Video (1.5 / 2.0)

- Multimodal transformer with native video token streams (frame patches + audio tokens + text).
- 1M-token context allows hour-long video understanding.

### §5.5 GPT-4o Vision / Claude 3.5/4 Sonnet/Opus Vision

- Image-only at frame level; client must sample frames.

### §5.6 What this tells us about CCL (BE-11)

**Every public video-understanding system is a generative-style learned encoder.** None of them has access to a per-tile reason-trace channel because **none of them built the video.** We built it. We have the labels. We can verify rather than infer. **CCL's exploitation of BPF reason-trace as ground truth is structurally impossible for any public system.** That is the deepest moat in the dossier.

---

## §6. World models — closest competitive surface

### §6.1 Google DeepMind Genie / Genie 2 (2024)

- Action-conditioned latent video model. Given an image + an action sequence, generate the next frames as if the image were a playable world.
- 11B parameter model; trained on internet gameplay video.
- **No explicit geometry.** The "world" lives entirely in the latent.

### §6.2 World Labs (Fei-Fei Li company, stealth → 2024 announce)

- Published intent: "spatially-intelligent" world models. Architecture not yet public.

### §6.3 Decart Oasis (2024)

- Real-time generative Minecraft-like model. Pure latent — no scene graph.

### §6.4 NVIDIA Cosmos (2025 CES)

- "World foundation model" platform. Pre-trained DiT + scenario simulators. Aimed at robotics/AV training.

### §6.5 What this tells us about the 13 Lokas + Antaranga (AIM 13)

All public world models are *learned latent worlds*. Bharat's 13 Lokas + Antaranga substrate is a **literal data-structured world model** — explicit geometry, explicit characters, explicit physics. **That data-grounded approach makes signed PCDU receipts possible; learned world models cannot produce them.**

---

## §7. Upscaling

### §7.1 Real-ESRGAN (Wang et al., 2021 — open weights)

- ESRGAN-class generator + degradation pipeline.
- Open-source; the reference architecture for our BE-4 Bharat Upscaler.

### §7.2 Topaz Video AI

- Proprietary. Engineering signal: multiple specialised models (Proteus, Iris, Artemis) — each a degradation-specific UNet.
- Strong quality; license-encumbered.

### §7.3 Magnific AI

- Latent diffusion upres (SD-XL family). Adds plausible detail at the cost of seed-non-determinism.

### §7.4 What this tells us about BU (BE-4)

We need exactly the Real-ESRGAN architectural recipe (ESRGAN generator, paired-data supervised training) but **trained on Bharat-rendered T720↔T4K pairs from RARG**. Two consequences:

1. **License-clean by construction** — no internet-scraped training data.
2. **Domain-matched** — Topaz trains on photographic video; Bharat trains on Bharat renders. Our distribution is narrower → higher quality per parameter.

---

## §8. The cross-cutting pattern

The public SOTA across all six domains (text→video, image→video, music, speech, video-understanding, world models) shares **one architectural commitment**: *everything-as-a-learned-model-over-tokens-of-something*. Spacetime patches, RVQ codec tokens, semantic tokens, action tokens. The learned-token-stream-transformer is the master pattern of 2023-26.

Bharat sits **orthogonal** to this commitment:

| Public SOTA | Bharat |
|---|---|
| Learn the world from data | Encode the world as a scene graph |
| Generate via probabilistic sampling | Generate via deterministic compilation (RARG) |
| Understand via learned encoders | Understand via reason-trace verification (CCL) |
| Audio via codec-token AR | Audio via rasa-grammar conductor + waveguide synthesis (BSE) |
| Receipts: none | Receipts: PCDU + BPF + signatures everywhere |
| Replayable: no | Replayable: yes by Charter Rule 4 |
| Auditable IP provenance: no | Auditable IP provenance: yes (signed weights, signed scene graph, no internet-scraped data) |

**Bharat is not a "better Sora". Bharat is a different category of system that happens to also produce video.** The structural choices commit us to a smaller per-shot generative capability today and a much larger system property — *certifiability* — that the public SOTA cannot retrofit without rebuilding from scratch.

That is the innovation thesis. That is what brother said is real. Everything in the engineering register is downstream of this.

---

## §9. Where this dossier ends and brother's verification begins

This dossier reflects my prior knowledge of these systems' published architectures. I cannot fetch live papers in this session. The cited papers and reports are real and findable; the *exact* parameter counts and training-data sizes may have shifted. The **structural claims** in §8 are stable — they follow from the architectural families, not from the numbers.

For each row brother wants to verify, the search queries are:

- Sora — "OpenAI Sora technical report 2024 spacetime patches"
- Veo — "Google DeepMind Veo technical paper 2024"
- MovieGen — "Meta MovieGen Cast of Characters paper 2024"
- MusicGen — "Meta MusicGen arXiv 2306.05284"
- V-JEPA — "Meta V-JEPA LeCun 2024"
- Genie 2 — "DeepMind Genie 2 announcement Dec 2024"
- Real-ESRGAN — "Wang Real-ESRGAN arXiv 2107.10833"

All freely accessible. No subscriptions. Brother can spot-check anything that doesn't sit right.
