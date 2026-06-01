/**
 * COGNITIVE-LOCK Phase 12 Gate · 67 — CIL External Flow
 *
 * Acceptance:
 *  - GET /api/cil/flow/steps returns the 8-step contract verbatim.
 *  - Replay: same body twice ⇒ identical cognitiveBundleHash.
 *  - Different cognitiveSeed ⇒ different bundle hash.
 *  - Default 6-step ExternalUserFlow surface remains untouched
 *    (exists as fallback when intent is absent — covered by Phase 6
 *    suite; here we just confirm the new 8-step contract).
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

const runBody = (overrides: Record<string, unknown> = {}) => ({
  userId: 'ext-cil-user',
  jobId: 'cil-replay-1',
  producer: 'external-creator',
  createdAtUtc: '2026-05-04T12:00:00Z',
  recipeHash: 'rrrr'.padEnd(64, 'r'),
  videoContentHash: 'vvvv'.padEnd(64, 'v'),
  title: 'Replay Demo',
  description: 'flow replay',
  tags: ['cil'],
  language: 'en',
  pace: 'balanced',
  tone: 'neutral',
  audience: 'learner',
  multilingualHash: 'mmmm'.padEnd(64, 'm'),
  parallaxHash:    'pppp'.padEnd(64, 'p'),
  cinematicHash:   'cccc'.padEnd(64, 'c'),
  shots: [
    { durationSeconds: 3.0, novelty: 0.8, audioEnergy: 0.6 },
    { durationSeconds: 2.5, novelty: 0.5, audioEnergy: 0.4 },
  ],
  cognitiveSeed: 42,
  epsilonMax: 5.0,
  ...overrides,
});

test.describe('Phase 12 · 67 cil-external-flow', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('steps contract is the published 8-step list', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.get('/api/cil/flow/steps')).json();
    expect(j.steps).toEqual([
      'kit-check', 'recipe-build', 'render',
      'cil-predict', 'cil-simulate',
      'sign', 'publish', 'verify',
    ]);
    await ctx.dispose();
  });

  test('replay equality: same body twice ⇒ identical bundle hash', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j1 = await (await ctx.post('/api/cil/flow/run', { data: runBody() })).json();
    const j2 = await (await ctx.post('/api/cil/flow/run', { data: runBody() })).json();
    expect(j1.success).toBeTruthy();
    expect(j2.success).toBeTruthy();
    expect(j1.cognitiveBundleHash).toBe(j2.cognitiveBundleHash);
    await ctx.dispose();
  });

  test('different seed ⇒ different bundle hash', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const a = await (await ctx.post('/api/cil/flow/run',
      { data: runBody({ cognitiveSeed: 1 }) })).json();
    const b = await (await ctx.post('/api/cil/flow/run',
      { data: runBody({ cognitiveSeed: 2 }) })).json();
    expect(a.cognitiveBundleHash).not.toBe(b.cognitiveBundleHash);
    await ctx.dispose();
  });
});
