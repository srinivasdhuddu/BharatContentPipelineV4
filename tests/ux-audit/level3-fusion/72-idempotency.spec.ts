/**
 * LEVEL3 Phase 17 Gate · 72 — Idempotency
 *
 * Acceptance:
 *  - POST /api/cil/flow/run twice with the same Idempotency-Key
 *    returns byte-equal `cognitiveBundleHash` AND the second response
 *    carries header `Idempotency-Replayed: true`.
 *  - Same body twice (no header) ⇒ second response also carries
 *    `Idempotency-Replayed: true` (body-hash key path).
 *  - Different body ⇒ different cache slot ⇒ second response is fresh
 *    (`Idempotency-Replayed: false`).
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';
const BASELINE = 'deadbeef'.padEnd(64, '0');

const runBody = (overrides: Record<string, unknown> = {}) => ({
  userId: 'ext-idem-user',
  jobId: 'idem-job-1',
  producer: 'external-creator',
  createdAtUtc: '2026-05-04T12:00:00Z',
  recipeHash: BASELINE,
  videoContentHash: 'vvvv'.padEnd(64, 'v'),
  title: 'Idem Demo',
  description: 'phase 17',
  tags: ['idem'],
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

test.describe('Phase 17 · 72 idempotency', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('explicit Idempotency-Key replays the same response byte-equal', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const headers = { 'Idempotency-Key': 'lock3-test-' + Date.now() };

    const r1 = await ctx.post('/api/cil/flow/run', { headers, data: runBody() });
    const r2 = await ctx.post('/api/cil/flow/run', { headers, data: runBody() });

    const j1 = await r1.json();
    const j2 = await r2.json();

    expect(j1.cognitiveBundleHash).toBe(j2.cognitiveBundleHash);
    expect(r1.headers()['idempotency-replayed']).toBe('false');
    expect(r2.headers()['idempotency-replayed']).toBe('true');
    await ctx.dispose();
  });

  test('body-hash replays when no explicit header is supplied', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const body = runBody({ jobId: 'idem-body-' + Date.now() });

    const r1 = await ctx.post('/api/cil/flow/run', { data: body });
    const r2 = await ctx.post('/api/cil/flow/run', { data: body });

    const j1 = await r1.json();
    const j2 = await r2.json();

    expect(j1.cognitiveBundleHash).toBe(j2.cognitiveBundleHash);
    expect(r2.headers()['idempotency-replayed']).toBe('true');
    expect(r2.headers()['idempotency-key']).toMatch(/^body:/);
    await ctx.dispose();
  });

  test('different body ⇒ different cache slot', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const a = runBody({ jobId: 'idem-A-' + Date.now() });
    const b = runBody({ jobId: 'idem-B-' + Date.now() });

    const r1 = await ctx.post('/api/cil/flow/run', { data: a });
    const r2 = await ctx.post('/api/cil/flow/run', { data: b });

    expect(r1.headers()['idempotency-replayed']).toBe('false');
    expect(r2.headers()['idempotency-replayed']).toBe('false');
    expect(r1.headers()['idempotency-key']).not.toBe(r2.headers()['idempotency-key']);
    await ctx.dispose();
  });
});
