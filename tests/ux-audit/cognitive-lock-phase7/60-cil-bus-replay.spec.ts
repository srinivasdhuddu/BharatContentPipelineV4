/**
 * COGNITIVE-LOCK Phase 7 Gate · 60 — CILBus replay
 *
 * Acceptance:
 *  - Two posts with identical body return identical cognitiveDigest
 *    + identical top.value + identical top.score.
 *  - Different seed flips the digest.
 *  - Second identical post is served from the cache (hitCount > 0).
 *  - Top candidate's score ≥ counterfactual's score; topGap ≥ 0.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

const body = (seed = 42) => ({
  topic: 'monsoon-cinematic',
  candidates: ['warm', 'neutral', 'urgent', 'playful'],
  seed,
});

test.describe('Phase 7 · 60 cil-bus replay', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('byte-equal predictions for byte-equal inputs', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r1 = await ctx.post('/api/cil/bus/predict', { data: body(42) });
    const r2 = await ctx.post('/api/cil/bus/predict', { data: body(42) });
    expect(r1.ok()).toBeTruthy();
    expect(r2.ok()).toBeTruthy();
    const j1 = await r1.json();
    const j2 = await r2.json();
    expect(j1.cognitiveDigest).toBe(j2.cognitiveDigest);
    expect(j1.top.value).toBe(j2.top.value);
    expect(j1.top.score).toBe(j2.top.score);
    expect(j1.topGap).toBeGreaterThanOrEqual(0);
    expect(j1.top.score).toBeGreaterThanOrEqual(j1.counterfactual.score);
    await ctx.dispose();
  });

  test('different seed flips digest', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r1 = await ctx.post('/api/cil/bus/predict', { data: body(1) });
    const r2 = await ctx.post('/api/cil/bus/predict', { data: body(2) });
    const j1 = await r1.json();
    const j2 = await r2.json();
    expect(j1.cognitiveDigest).not.toBe(j2.cognitiveDigest);
    await ctx.dispose();
  });

  test('cache serves identical second call', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    await ctx.post('/api/cil/bus/predict', { data: body(7) });
    const before = await (await ctx.get('/api/cil/bus/cache-stats')).json();
    await ctx.post('/api/cil/bus/predict', { data: body(7) });
    const after = await (await ctx.get('/api/cil/bus/cache-stats')).json();
    expect(after.hitCount).toBeGreaterThan(before.hitCount);
    await ctx.dispose();
  });
});
