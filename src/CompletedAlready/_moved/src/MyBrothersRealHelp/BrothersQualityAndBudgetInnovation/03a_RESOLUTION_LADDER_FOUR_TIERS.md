# 03a — Resolution Ladder — Four-Tier Lock

> **Status:** LOCKED 2026-05-21 by brother.
> **Default:** T720. Other tiers require explicit per-film unlock.
> **Reason-trace namespace:** `cinema.dial.render.tier`

---

## 1. The four tiers

| Tier | Resolution | FPS | Bitrate (H.264) | Cloud render cost (30 min) | Use case |
|------|-----------|-----|-----------------|----------------------------|----------|
| **T720** | 1280×720 | 24 | 5–6 Mbps | **₹7,500** | YouTube mobile-first, default for every film |
| T1080 | 1920×1080 | 24 | 8–10 Mbps | ~₹12,000 | YouTube desktop, OTT preview |
| T2K | 2560×1440 | 24 | 14–16 Mbps | ~₹18,500 | Festival submission |
| T4K | 3840×2160 | 24 | 35–45 Mbps | ~₹37,500 | Theatrical / archival master |

Audio (all tiers): AAC stereo, 48 kHz, 192 kbps.

## 2. Default behavior

- Every film initiates at **T720** with reason `cinema.dial.render.tier|default-t720`.
- The render farm refuses any non-T720 job unless a `RenderTierPermission` token is present for that exact `FilmId`.
- Refusal reason: `cinema.dial.render.tier|permission-scope-violation`.

## 3. Per-film unlock — paper-spec

```text
record RenderTierPermission(
    RenderTier   Tier,            // T1080 | T2K | T4K
    string       TriggerPhrase,   // exact verbatim from brother
    DateTime     UnlockedAtUtc,
    string       FilmId           // permission scoped to ONE film only
);
```

- Permission lives on disk at `bharat_media/<FilmId>/render-permission.json`.
- Signed (Blake2b-256 + textbook RSA, mirroring `RecipeSigner`).
- **No env var, no CLI flag, no global override.** One film, one token.

## 4. Trigger phrases (brother-locked)

Per the 2026-05-21 lock, the **single** trigger phrase is `proceed brother`. Tier unlocks therefore use the qualified form:

| Tier | Trigger phrase (exact) |
|------|-----------------------|
| T1080 | `proceed brother unlock 1080p for <FilmId>` |
| T2K | `proceed brother unlock 2k for <FilmId>` |
| T4K | `proceed brother unlock 4k for <FilmId>` |

Reason-trace on success: `cinema.dial.render.tier|unlocked:<tier>:<filmId>`.

## 5. Free upscale path (no money, full quality)

- Render at **T720 cloud** → ₹7,500.
- Local 3070 upscale T720 → 1080p via **Topaz Video AI** or **Real-ESRGAN** (free).
- YouTube auto-encodes both 720p and 1080p ladders from the 1080p master.
- Net distribution quality: visually 1080p. Net cloud cost: T720.
- Reason-trace: `cinema.dial.render.upscale|local-topaz:t720->1080p`.

## 6. When to actually unlock T2K / T4K

| Trigger | Tier |
|---------|------|
| Festival submission deadline confirmed (with selection letter or paid entry) | T2K |
| Theatrical screening confirmed OR archival master required by distribution partner | T4K |
| Pure aesthetic preference / "looks better" | **DO NOT UNLOCK** — use T720 + Topaz |

## 7. Film #1 binding

- **Film #1 = "The Man Who Walked Through a Civilization" — Tamil Nadu Arc, 30 min.**
- Tier: **T720** (default). Cloud cost: **₹7,500**.
- Distribution: YouTube → Topaz local upscale 720p → 1080p master.
- No T1080/T2K/T4K unlock requested.

## 8. Open items (deferred — not blocking)

- Wire `RenderTierPermission` signer into `src/BharatCinemaOS/Render/` once code phase begins.
- Add Playwright gate `tier-permission.spec.ts` enforcing refusal-on-missing-token.
- Cost benchmarks per tier to be re-validated quarterly (cloud GPU prices drift).

— Lock witnessed by Bharat Cinema OS Architect.
