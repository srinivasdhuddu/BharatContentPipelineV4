/**
 * LEVEL3 Phase 14 Gate · 69 — Publish Gate
 *
 * Acceptance:
 *  - /api/cil/flow/publish-gate is a pure evaluator: healthy ⇒ allow;
 *    low outcome / low retention / high drop-off ⇒ propose hold with
 *    namespaced reason VL.fuse.publish.<axis>.
 *  - /api/cil/flow/publish-gate with NaN ⇒ frozen reason; no throw.
 *  - /api/cil/flow/run surfaces a publishHold object on every report.
 *  - PublishHold NEVER vetoes the saga: even when proposeHold=true the
 *    response carries provenance + a chosen-thumbnail receipt.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';
const BASELINE = 'deadbeef'.padEnd(64, '0');

const runBody = (overrides: Record<string, unknown> = {}) => ({
  userId: 'ext-pgate-user',
  jobId: 'pgate-job-1',
  producer: 'external-creator',
  createdAtUtc: '2026-05-04T12:00:00Z',
  recipeHash: BASELINE,
  videoContentHash: 'vvvv'.padEnd(64, 'v'),
  title: 'PGate Demo',
  description: 'phase 14',
  tags: ['pgate'],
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

test.describe('Phase 14 · 69 publish-gate', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('publish-gate healthy ⇒ allow', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/publish-gate',
      { data: { outcomeScore: 0.80, retentionArea: 0.75, dropOffCount: 0 } })).json();
    expect(j.proposeHold).toBeFalsy();
    expect(String(j.reason)).toMatch(/^VL\.fuse\.publish\.allow/);
    expect(j.thresholds.lowOutcome).toBe(0.30);
    await ctx.dispose();
  });

  test('publish-gate low outcome ⇒ hold with namespaced reason', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/publish-gate',
      { data: { outcomeScore: 0.10, retentionArea: 0.75, dropOffCount: 0 } })).json();
    expect(j.proposeHold).toBeTruthy();
    expect(String(j.reason)).toMatch(/^VL\.fuse\.publish\.low-outcome/);
    await ctx.dispose();
  });

  test('publish-gate low retention ⇒ hold with namespaced reason', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/publish-gate',
      { data: { outcomeScore: 0.80, retentionArea: 0.10, dropOffCount: 0 } })).json();
    expect(j.proposeHold).toBeTruthy();
    expect(String(j.reason)).toMatch(/^VL\.fuse\.publish\.low-retention/);
    await ctx.dispose();
  });

  test('publish-gate high drop-off ⇒ hold with namespaced reason', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/publish-gate',
      { data: { outcomeScore: 0.80, retentionArea: 0.75, dropOffCount: 5 } })).json();
    expect(j.proposeHold).toBeTruthy();
    expect(String(j.reason)).toMatch(/^VL\.fuse\.publish\.high-dropoff/);
    await ctx.dispose();
  });

  test('flow ⇒ publishHold present and saga still publishes', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/run', { data: runBody() })).json();
    expect(j.success).toBeTruthy();
    expect(j.publishHold).not.toBeNull();
    expect(typeof j.publishHold.proposeHold).toBe('boolean');
    expect(String(j.publishHold.reason)).toMatch(/^VL\.fuse\.publish\./);
    // Receipt path is surfaced via verification + provenance non-null.
    expect(j.provenance).not.toBeNull();
    expect(j.verification.signatureValid).toBeTruthy();
    await ctx.dispose();
  });

  test('flow with frozen predict + simulate ⇒ publishHold = frozen, but no throw', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/run',
      { data: runBody({ epsilonMax: 0.05 }) })).json();
    // success may be false because cil-predict / cil-simulate fail their step;
    // the contract is that publishHold is surfaced as frozen.
    expect(j.publishHold).not.toBeNull();
    expect(String(j.publishHold.reason)).toBe('VL.fuse.publish.frozen');
    expect(j.publishHold.proposeHold).toBeFalsy();
    await ctx.dispose();
  });
});
