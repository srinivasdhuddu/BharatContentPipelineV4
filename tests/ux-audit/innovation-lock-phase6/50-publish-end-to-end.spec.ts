/**
 * INNOVATION-LOCK Phase 6 Gate · 50-publish + 51-provenance-verify + 52-external-user
 *
 * Acceptance:
 *  50 — POST /publish/run returns audit trail with verification.signatureValid=true,
 *       deterministic externalVideoId across two identical posts.
 *  51 — Tampering with VideoContentHash before /publish/verify must report
 *       hashMatches=false (independent verifier).
 *  52 — External-user 6-step flow returns success=true and 6 ordered ok steps;
 *       missing recipeHash aborts cleanly at kit-check.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

function body(overrides: Record<string, unknown> = {}) {
  return {
    jobId: 'p6-job',
    producer: 'bharat-content-pipeline',
    recipeHash: 'rrrr'.padEnd(64, 'r'),
    videoContentHash: 'vvvv'.padEnd(64, 'v'),
    title: 'Innovation-Lock demo',
    description: 'external user shipping',
    tags: ['demo'],
    language: 'en',
    primitiveCallCounts: { seed: 1, sign: 1 },
    thumbnails: [
      { id: 'a', width: 1280, height: 720, laplacianVariance: 100, saliencyMean: 0.4 },
      { id: 'b', width: 1280, height: 720, laplacianVariance: 200, saliencyMean: 0.7 },
    ],
    ...overrides,
  };
}

test.describe('Phase 6 · 50 publish-end-to-end', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('signed audit trail, deterministic externalVideoId', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r1 = await ctx.post('/api/innovation-lock/publish/run', { data: body() });
    const r2 = await ctx.post('/api/innovation-lock/publish/run', { data: body() });
    expect(r1.ok()).toBeTruthy();
    expect(r2.ok()).toBeTruthy();
    const j1 = await r1.json();
    const j2 = await r2.json();
    expect(j1.verification.signatureValid).toBe(true);
    expect(j1.verification.hashMatches).toBe(true);
    expect(j1.receipt.externalVideoId).toBe(j2.receipt.externalVideoId);
    expect(j1.receipt.publishHash).toBe(j2.receipt.publishHash);
    expect(j1.receipt.chosenThumbnailId).toBe('b');
    await ctx.dispose();
  });
});

test.describe('Phase 6 · 51 provenance-verify', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('independent verifier catches tampering', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const run = await ctx.post('/api/innovation-lock/publish/run', { data: body() });
    const j = await run.json();
    const prov = j.provenance;

    // Honest verify -> ok.
    const okBody = {
      jobId: prov.jobId, producer: prov.producer, createdAtUtc: prov.createdAtUtc,
      recipeHashBlake2b: prov.recipeHashBlake2b,
      videoContentHash: prov.videoContentHash,
      primitiveCallCounts: prov.primitiveCallCounts,
      contentHashBlake2b: prov.contentHashBlake2b,
      signatureHex: prov.signatureHex,
    };
    const okR = await ctx.post('/api/innovation-lock/publish/verify', { data: okBody });
    const okJ = await okR.json();
    expect(okJ.hashMatches).toBe(true);
    expect(okJ.signatureValid).toBe(true);

    // Tampered verify -> hash mismatch.
    const badR = await ctx.post('/api/innovation-lock/publish/verify',
      { data: { ...okBody, videoContentHash: '0'.repeat(64) } });
    const badJ = await badR.json();
    expect(badJ.hashMatches).toBe(false);
    await ctx.dispose();
  });
});

test.describe('Phase 6 · 52 external-user flow', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('six-step ordered flow succeeds, kit-check aborts on missing recipe', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.post('/api/innovation-lock/publish/external', { data: body() });
    const j = await r.json();
    expect(j.success).toBe(true);
    expect(j.steps).toHaveLength(6);
    const expected = ['kit-check', 'recipe-build', 'render', 'sign', 'publish', 'verify'];
    expect(j.steps.map((s: any) => s.step)).toEqual(expected);
    expect(j.audit.verification.signatureValid).toBe(true);

    const bad = await ctx.post('/api/innovation-lock/publish/external',
      { data: body({ recipeHash: '' }) });
    const badJ = await bad.json();
    expect(badJ.success).toBe(false);
    expect(badJ.steps[badJ.steps.length - 1].step).toBe('kit-check');
    expect(badJ.audit).toBeNull();
    await ctx.dispose();
  });
});
