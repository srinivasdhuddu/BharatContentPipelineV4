/**
 * INNOVATION-LOCK Phase 4 Gate · 30-2d5-parallax + 31-2d5-determinism
 *
 * Acceptance:
 *  (a) POST /api/innovation-lock/parallax/plan with 4 prompts returns
 *      shots, manifestHash, pacing.stationaryDist (sums to 1), and per-
 *      shot fg/mg/bg fractions that sum to 1.
 *  (b) Same (jobId, seed, prompts) -> identical manifestHash.
 *  (c) Different seed -> different manifestHash.
 *  (d) Foreground motion magnitude > background motion magnitude (parallax).
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';
const PROMPTS = ['intro-shot', 'body-a', 'body-b', 'outro-shot'];

test.describe('Phase 4 · 30 2.5D parallax plan', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('plan returns manifest with valid layer fractions and parallax magnitudes', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.post('/api/innovation-lock/parallax/plan', {
      data: { jobId: 'p4-job', seed: 4242, prompts: PROMPTS, width: 320, height: 180, fps: 24 }
    });
    expect(r.ok()).toBeTruthy();
    const j = await r.json();
    expect(typeof j.manifestHash).toBe('string');
    expect(j.manifestHash.length).toBeGreaterThan(32);

    // Stationary distribution is a probability vector.
    const piSum = j.pacing.stationaryDist.reduce((a: number, b: number) => a + b, 0);
    expect(Math.abs(piSum - 1)).toBeLessThan(1e-6);

    expect(j.shots.length).toBe(PROMPTS.length);
    for (const s of j.shots) {
      expect(Math.abs(s.fg + s.mg + s.bg - 1)).toBeLessThan(1e-6);
      // Foreground gets more displacement than background.
      const fgMag = Math.abs(s.lastPose.fgDx) + Math.abs(s.lastPose.fgDy);
      const bgMag = Math.abs(s.lastPose.bgDx) + Math.abs(s.lastPose.bgDy);
      expect(fgMag).toBeGreaterThan(bgMag);
    }
    await ctx.dispose();
  });
});

test.describe('Phase 4 · 31 2.5D determinism', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('same seed → identical manifestHash; different seed → different hash', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const body = { jobId: 'p4-det', seed: 7777, prompts: PROMPTS, width: 320, height: 180, fps: 24 };
    const r1 = await ctx.post('/api/innovation-lock/parallax/plan', { data: body });
    const r2 = await ctx.post('/api/innovation-lock/parallax/plan', { data: body });
    const r3 = await ctx.post('/api/innovation-lock/parallax/plan', { data: { ...body, seed: 9999 } });
    const [j1, j2, j3] = await Promise.all([r1.json(), r2.json(), r3.json()]);
    expect(j1.manifestHash).toBe(j2.manifestHash);
    expect(j1.manifestHash).not.toBe(j3.manifestHash);
    await ctx.dispose();
  });
});
