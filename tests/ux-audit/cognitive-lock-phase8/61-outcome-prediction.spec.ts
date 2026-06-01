/**
 * COGNITIVE-LOCK Phase 8 Gate · 61 — Outcome Prediction
 *
 * Acceptance:
 *  - Same body twice ⇒ identical engagement triple + identical
 *    cognitiveDigest.
 *  - All three engagement components ∈ [0,1].
 *  - Tampering with recipeHash flips retention by ≥ 1e-3.
 *  - Different audience returns a different Top engagement triple
 *    (each audience has its own scoring head).
 *  - allScores includes all three audience tags.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

const body = (overrides: Record<string, unknown> = {}) => ({
  recipeHash: 'rrrr'.padEnd(64, 'r'),
  multilingualHash: 'mmmm'.padEnd(64, 'm'),
  parallaxHash: 'pppp'.padEnd(64, 'p'),
  cinematicHash: 'cccc'.padEnd(64, 'c'),
  audience: 'family',
  seed: 42,
  ...overrides,
});

test.describe('Phase 8 · 61 outcome-prediction', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('byte-equal triple + digest for byte-equal inputs', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r1 = await ctx.post('/api/cil/outcome/predict', { data: body() });
    const r2 = await ctx.post('/api/cil/outcome/predict', { data: body() });
    expect(r1.ok()).toBeTruthy();
    expect(r2.ok()).toBeTruthy();
    const j1 = await r1.json();
    const j2 = await r2.json();
    expect(j1.cognitiveDigest).toBe(j2.cognitiveDigest);
    expect(j1.top.engagement.predictedRetention).toBe(j2.top.engagement.predictedRetention);
    expect(j1.top.engagement.predictedShares).toBe(j2.top.engagement.predictedShares);
    expect(j1.top.engagement.predictedQuality).toBe(j2.top.engagement.predictedQuality);
    for (const k of ['predictedRetention', 'predictedShares', 'predictedQuality'] as const) {
      expect(j1.top.engagement[k]).toBeGreaterThanOrEqual(0);
      expect(j1.top.engagement[k]).toBeLessThanOrEqual(1);
    }
    await ctx.dispose();
  });

  test('tampering recipeHash flips retention by >= 1e-3', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const clean = await (await ctx.post('/api/cil/outcome/predict', { data: body() })).json();
    const dirty = await (await ctx.post('/api/cil/outcome/predict',
      { data: body({ recipeHash: '0'.repeat(64) }) })).json();
    const dr = Math.abs(clean.top.engagement.predictedRetention - dirty.top.engagement.predictedRetention);
    expect(dr).toBeGreaterThanOrEqual(1e-3);
    expect(clean.cognitiveDigest).not.toBe(dirty.cognitiveDigest);
    await ctx.dispose();
  });

  test('different audience yields different Top engagement triple', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const fam = await (await ctx.post('/api/cil/outcome/predict', { data: body({ audience: 'family' }) })).json();
    const fan = await (await ctx.post('/api/cil/outcome/predict', { data: body({ audience: 'fan' }) })).json();
    expect(fam.top.audience).toBe('family');
    expect(fan.top.audience).toBe('fan');
    expect(fam.top.engagement.predictedRetention).not.toBe(fan.top.engagement.predictedRetention);
    // allScores from both calls should mention all three audiences.
    const audsFam = (fam.allScores as { reasons: string[] }[]).map(c => c.reasons[0]).join(' ');
    expect(audsFam).toContain('audience=family');
    expect(audsFam).toContain('audience=learner');
    expect(audsFam).toContain('audience=fan');
    await ctx.dispose();
  });
});
