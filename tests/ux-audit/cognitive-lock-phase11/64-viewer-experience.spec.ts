/**
 * COGNITIVE-LOCK Phase 11 Gate · 64 — Viewer Experience Simulator
 *
 * Acceptance:
 *  - Same (manifest, seed) twice ⇒ byte-equal samples and digest.
 *  - Samples ∈ [0,1]; samples[0] = 1.0; areaUnder ∈ [0,1].
 *  - Different seed ⇒ at least one sample differs.
 *  - Empty shots returns 400.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

const manifest = (overrides: Partial<{ seed: number }> = {}) => ({
  shots: [
    { durationSeconds: 3.0, novelty: 0.8, audioEnergy: 0.6 },
    { durationSeconds: 2.5, novelty: 0.5, audioEnergy: 0.4 },
    { durationSeconds: 4.0, novelty: 0.9, audioEnergy: 0.7 },
    { durationSeconds: 2.0, novelty: 0.3, audioEnergy: 0.2 },
  ],
  seed: overrides.seed ?? 42,
});

test.describe('Phase 11 · 64 viewer-experience', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('replay equality: same (manifest, seed) ⇒ byte-equal samples + digest', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j1 = await (await ctx.post('/api/cil/experience/simulate', { data: manifest() })).json();
    const j2 = await (await ctx.post('/api/cil/experience/simulate', { data: manifest() })).json();
    expect(j1.cognitiveDigest).toBe(j2.cognitiveDigest);
    expect(j1.samples.length).toBe(j2.samples.length);
    for (let i = 0; i < j1.samples.length; i++) expect(j1.samples[i]).toBe(j2.samples[i]);
    expect(j1.samples[0]).toBe(1.0);
    expect(j1.areaUnder).toBeGreaterThanOrEqual(0);
    expect(j1.areaUnder).toBeLessThanOrEqual(1);
    for (const s of j1.samples) {
      expect(s).toBeGreaterThanOrEqual(0);
      expect(s).toBeLessThanOrEqual(1);
    }
    await ctx.dispose();
  });

  test('different seed ⇒ at least one sample differs', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const a = await (await ctx.post('/api/cil/experience/simulate', { data: manifest({ seed: 1 }) })).json();
    const b = await (await ctx.post('/api/cil/experience/simulate', { data: manifest({ seed: 2 }) })).json();
    let anyDiff = false;
    for (let i = 0; i < a.samples.length; i++) if (a.samples[i] !== b.samples[i]) { anyDiff = true; break; }
    expect(anyDiff).toBeTruthy();
    expect(a.cognitiveDigest).not.toBe(b.cognitiveDigest);
    await ctx.dispose();
  });

  test('empty shots ⇒ 400', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.post('/api/cil/experience/simulate', { data: { shots: [], seed: 1 } });
    expect(r.status()).toBe(400);
    await ctx.dispose();
  });
});
