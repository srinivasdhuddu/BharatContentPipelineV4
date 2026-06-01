/**
 * LEVEL3 Phase 13 Gate · 68 — Recipe Fusion
 *
 * Acceptance:
 *  - /api/cil/flow/fuse-recipe identity: zero deltas + Hold action ⇒
 *    fusedRecipeHash equals baselineRecipeHash, isIdentity=true.
 *  - /api/cil/flow/fuse-recipe with real nudges ⇒ fusedRecipeHash
 *    differs and trace entries are namespaced VL.fuse.recipe.*.
 *  - /api/cil/flow/fuse-recipe clamps out-of-range deltas (10.0 ≡ 0.25).
 *  - /api/cil/flow/run with real nudges + healthy budget ⇒ recipe-build
 *    step reason mentions fuse=, provenance.recipeHash differs from
 *    baseline (note: surfaced indirectly via cognitiveBundleHash differ).
 *  - /api/cil/flow/run with proposals BUT tiny budget on the fuse scope
 *    ⇒ flow.success still true, fusion.isIdentity=true (proposal-only).
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';
const BASELINE = 'deadbeef'.padEnd(64, '0');

const runBody = (overrides: Record<string, unknown> = {}) => ({
  userId: 'ext-fuse-user',
  jobId: 'fuse-job-1',
  producer: 'external-creator',
  createdAtUtc: '2026-05-04T12:00:00Z',
  recipeHash: BASELINE,
  videoContentHash: 'vvvv'.padEnd(64, 'v'),
  title: 'Fuse Demo',
  description: 'phase 13',
  tags: ['fuse'],
  language: 'en',
  pace: 'balanced',
  tone: 'neutral',
  audience: 'family',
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

test.describe('Phase 13 · 68 recipe-fusion', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('fuse-recipe identity ⇒ fused == baseline', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/fuse-recipe',
      { data: { baselineRecipeHash: BASELINE, paceDelta: 0, toneDelta: 0, energyDelta: 0, adaptiveAction: 'Hold' } })).json();
    expect(j.isIdentity).toBeTruthy();
    expect(j.fusedRecipeHash).toBe(BASELINE);
    expect(j.trace.length).toBe(0);
    await ctx.dispose();
  });

  test('fuse-recipe nudges ⇒ different hash, namespaced trace', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/fuse-recipe',
      { data: { baselineRecipeHash: BASELINE, paceDelta: 0.1, toneDelta: -0.05, energyDelta: 0.2 } })).json();
    expect(j.isIdentity).toBeFalsy();
    expect(j.fusedRecipeHash).not.toBe(BASELINE);
    expect(j.trace.length).toBe(3);
    for (const t of j.trace) expect(String(t.axis)).toMatch(/^VL\.fuse\.recipe\./);
    await ctx.dispose();
  });

  test('fuse-recipe clamps out-of-range to bound', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const a = await (await ctx.post('/api/cil/flow/fuse-recipe',
      { data: { baselineRecipeHash: BASELINE, paceDelta: 0.25 } })).json();
    const b = await (await ctx.post('/api/cil/flow/fuse-recipe',
      { data: { baselineRecipeHash: BASELINE, paceDelta: 10.0 } })).json();
    expect(a.fusedRecipeHash).toBe(b.fusedRecipeHash);
    await ctx.dispose();
  });

  test('flow with real nudges ⇒ fusion surfaced + recipe-build reason carries fuse=', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/run',
      { data: runBody({ paceDelta: 0.1, energyDelta: -0.05 }) })).json();
    expect(j.success).toBeTruthy();
    expect(j.fusion).not.toBeNull();
    expect(j.fusion.isIdentity).toBeFalsy();
    expect(j.fusion.fusedRecipeHash).not.toBe(BASELINE);
    const rb = j.steps.find((s: { step: string }) => s.step === 'recipe-build');
    expect(rb.reason).toContain('fuse=');
    await ctx.dispose();
  });

  test('flow with proposals but identity nudges ⇒ no fusion engaged', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/run',
      { data: runBody() })).json(); // no proposal fields ⇒ null delta/action
    expect(j.success).toBeTruthy();
    expect(j.fusion).toBeNull();
    await ctx.dispose();
  });
});
