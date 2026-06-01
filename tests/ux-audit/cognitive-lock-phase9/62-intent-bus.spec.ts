/**
 * COGNITIVE-LOCK Phase 9 Gate · 62 — Intent Bus
 *
 * Acceptance:
 *  - GET /api/cil/intent/options returns 3×3×3 valid tags + default.
 *  - POST /api/cil/intent/apply with same (baseSeed, intent) twice ⇒
 *    identical derivedSeed + identical intentDigest.
 *  - Different intent on same baseSeed ⇒ different derivedSeed but
 *    deltas remain in published bounds.
 *  - Invalid pace/tone/audience returns 400.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 9 · 62 intent-bus', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('options enumerates 3×3×3 + default', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.get('/api/cil/intent/options');
    expect(r.ok()).toBeTruthy();
    const j = await r.json();
    expect(j.paces).toEqual(['slow', 'balanced', 'fast']);
    expect(j.tones).toEqual(['warm', 'neutral', 'urgent']);
    expect(j.audiences).toEqual(['family', 'learner', 'fan']);
    expect(j.default.pace).toBe('balanced');
    await ctx.dispose();
  });

  test('same (baseSeed, intent) ⇒ identical derivedSeed + digest', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const body = { baseSeed: 42, pace: 'balanced', tone: 'neutral', audience: 'family' };
    const j1 = await (await ctx.post('/api/cil/intent/apply', { data: body })).json();
    const j2 = await (await ctx.post('/api/cil/intent/apply', { data: body })).json();
    expect(j1.derivedSeed).toBe(j2.derivedSeed);
    expect(j1.intentDigest).toBe(j2.intentDigest);
    expect(j1.canonicalJson).toBe(j2.canonicalJson);
    await ctx.dispose();
  });

  test('different intent ⇒ different derivedSeed; bounded deltas', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const slow = await (await ctx.post('/api/cil/intent/apply',
      { data: { baseSeed: 42, pace: 'slow', tone: 'warm', audience: 'family' } })).json();
    const fast = await (await ctx.post('/api/cil/intent/apply',
      { data: { baseSeed: 42, pace: 'fast', tone: 'urgent', audience: 'fan' } })).json();
    expect(slow.derivedSeed).not.toBe(fast.derivedSeed);
    for (const j of [slow, fast]) {
      expect(j.deltas.parallaxPaceBias).toBeGreaterThanOrEqual(-0.4);
      expect(j.deltas.parallaxPaceBias).toBeLessThanOrEqual(0.4);
      expect(j.deltas.shotLanguageWarmthBias).toBeGreaterThanOrEqual(-0.3);
      expect(j.deltas.shotLanguageWarmthBias).toBeLessThanOrEqual(0.3);
      expect(j.deltas.dwellTimeMultiplier).toBeGreaterThanOrEqual(0.7);
      expect(j.deltas.dwellTimeMultiplier).toBeLessThanOrEqual(1.3);
    }
    await ctx.dispose();
  });

  test('invalid intent returns 400', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.post('/api/cil/intent/apply',
      { data: { baseSeed: 1, pace: 'medium', tone: 'warm', audience: 'family' } });
    expect(r.status()).toBe(400);
    await ctx.dispose();
  });
});
