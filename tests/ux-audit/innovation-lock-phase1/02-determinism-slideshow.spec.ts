/**
 * INNOVATION-LOCK Phase 1 Gate · 02-determinism-slideshow
 *
 * Acceptance: two consecutive fetches of the recipe with the same
 * (jobId, seed, language) yield identical contentHashBlake2b and
 * identical signatureHex. This is the on-the-wire proof of the
 * determinism contract that SlideshowEndToEndDeterminismTests proves
 * in-process.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 1 · 02 determinism', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('same (jobId,seed) -> identical hash + signature across two API calls', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const url = '/api/innovation-lock/slideshow/recipe?jobId=det-001&seed=42&language=hi&duration=60';

    const r1 = await ctx.get(url);
    const r2 = await ctx.get(url);
    expect(r1.ok()).toBeTruthy();
    expect(r2.ok()).toBeTruthy();

    const j1 = await r1.json();
    const j2 = await r2.json();
    expect(j1.contentHashBlake2b).toBe(j2.contentHashBlake2b);
    expect(j1.signatureHex).toBe(j2.signatureHex);
    expect(j1.plan.shots.length).toBe(j2.plan.shots.length);
    expect(j1.plan.shots.length).toBeGreaterThan(0);

    // Different seed -> different hash.
    const r3 = await ctx.get('/api/innovation-lock/slideshow/recipe?jobId=det-001&seed=99&language=hi&duration=60');
    const j3 = await r3.json();
    expect(j3.contentHashBlake2b).not.toBe(j1.contentHashBlake2b);

    await ctx.dispose();
  });
});
