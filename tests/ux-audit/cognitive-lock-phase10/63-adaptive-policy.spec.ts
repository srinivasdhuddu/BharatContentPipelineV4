/**
 * COGNITIVE-LOCK Phase 10 Gate · 63 — Adaptive Policy
 *
 * Acceptance:
 *  - GET /api/cil/adaptive/model returns frozen modelVersion + token.
 *  - POST /api/cil/adaptive/propose with same input twice ⇒ identical
 *    top action, identical qScore, identical cognitiveDigest.
 *  - For state (family, balanced, neutral) the trace set guarantees
 *    Top action is "hold".
 *  - Counterfactual is a different action with positive topGap.
 *  - Invalid state returns 400.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 10 · 63 adaptive-policy', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('frozen model surface advertises pinned weightsHash', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.get('/api/cil/adaptive/model');
    expect(r.ok()).toBeTruthy();
    const j = await r.json();
    expect(j.name).toBe('adaptive-policy');
    expect(j.token).toContain('adaptive-policy');
    expect(j.states).toBe(27);
    expect(j.actions).toEqual(['shorten', 'lengthen', 'hold']);
    expect(j.weightsHash).toMatch(/^[0-9a-f]+$/);
    await ctx.dispose();
  });

  test('replay equality: same input twice ⇒ identical proposal + digest', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const body = { audience: 'family', pace: 'balanced', tone: 'neutral', seed: 7 };
    const j1 = await (await ctx.post('/api/cil/adaptive/propose', { data: body })).json();
    const j2 = await (await ctx.post('/api/cil/adaptive/propose', { data: body })).json();
    expect(j1.top.action).toBe(j2.top.action);
    expect(j1.top.qScore).toBe(j2.top.qScore);
    expect(j1.cognitiveDigest).toBe(j2.cognitiveDigest);
    await ctx.dispose();
  });

  test('trace-driven preference: family/balanced/neutral prefers "hold"', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const body = { audience: 'family', pace: 'balanced', tone: 'neutral', seed: 1 };
    const j = await (await ctx.post('/api/cil/adaptive/propose', { data: body })).json();
    expect(j.top.action).toBe('hold');
    expect(j.counterfactual).not.toBeNull();
    expect(j.counterfactual.action).not.toBe('hold');
    expect(j.topGap).toBeGreaterThan(0);
    await ctx.dispose();
  });

  test('invalid state returns 400', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.post('/api/cil/adaptive/propose',
      { data: { audience: 'kids', pace: 'slow', tone: 'warm', seed: 1 } });
    expect(r.status()).toBe(400);
    await ctx.dispose();
  });
});
