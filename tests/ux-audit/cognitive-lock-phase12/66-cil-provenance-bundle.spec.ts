/**
 * COGNITIVE-LOCK Phase 12 Gate · 66 — CIL Provenance Bundle
 *
 * Acceptance:
 *  - Run flow ⇒ provenance.primitiveCallCounts contains a key prefixed
 *    "cil.digest:" whose suffix is exactly 12 hex chars.
 *  - /api/cil/flow/verify with the genuine bundle returns
 *    overallValid=true and cognitive.hashMatches=true.
 *  - Tampering with any single bundle digest flips overallValid=false.
 *  - Tampering with provenance.contentHash flips signatureValid=false.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

const runBody = () => ({
  userId: 'ext-cil-user',
  jobId: 'cil-prov-1',
  producer: 'external-creator',
  createdAtUtc: '2026-05-04T12:00:00Z',
  recipeHash: 'rrrr'.padEnd(64, 'r'),
  videoContentHash: 'vvvv'.padEnd(64, 'v'),
  title: 'Prov Demo',
  description: 'bundle integrity',
  tags: ['cil'],
  language: 'en',
  pace: 'fast',
  tone: 'urgent',
  audience: 'fan',
  multilingualHash: 'mmmm'.padEnd(64, 'm'),
  parallaxHash:    'pppp'.padEnd(64, 'p'),
  cinematicHash:   'cccc'.padEnd(64, 'c'),
  shots: [
    { durationSeconds: 4.0, novelty: 0.7, audioEnergy: 0.5 },
    { durationSeconds: 3.0, novelty: 0.6, audioEnergy: 0.6 },
  ],
  cognitiveSeed: 99,
  epsilonMax: 5.0,
});

const verifyFromReport = (j: any) => ({
  cognitiveBundleHash: j.cognitiveBundleHash,
  outcomeDigest: j.bundle.outcomeDigest,
  intentDigest: j.bundle.intentDigest,
  adaptiveDigest: j.bundle.adaptiveDigest,
  experienceDigest: j.bundle.experienceDigest,
  provenanceJobId: j.provenance.jobId,
  provenanceProducer: 'external-creator',
  provenanceCreatedAtUtc: '2026-05-04T12:00:00Z',
  provenanceRecipeHash: 'rrrr'.padEnd(64, 'r'),
  provenanceVideoHash: 'vvvv'.padEnd(64, 'v'),
  provenancePrimitiveCallCounts: j.provenance.primitiveCallCounts,
  provenanceContentHash: j.provenance.contentHashBlake2b,
  provenanceSignatureHex: j.provenance.signatureHex,
});

test.describe('Phase 12 · 66 cil-provenance-bundle', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('cil.digest is embedded with 12-char suffix', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/run', { data: runBody() })).json();
    expect(j.success).toBeTruthy();
    const counts = j.provenance.primitiveCallCounts;
    const k = Object.keys(counts).find((x: string) => x.startsWith('cil.digest:'));
    expect(k).toBeDefined();
    expect(k!.slice('cil.digest:'.length).length).toBe(12);
    await ctx.dispose();
  });

  test('genuine bundle verifies; tampered bundle and tampered provenance both fail', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await (await ctx.post('/api/cil/flow/run', { data: runBody() })).json();

    const good = await (await ctx.post('/api/cil/flow/verify', { data: verifyFromReport(j) })).json();
    expect(good.overallValid).toBeTruthy();
    expect(good.cognitive.hashMatches).toBeTruthy();
    expect(good.provenance.signatureValid).toBeTruthy();

    const tamperedBundle = { ...verifyFromReport(j), outcomeDigest: 'tampered' };
    const bad = await (await ctx.post('/api/cil/flow/verify', { data: tamperedBundle })).json();
    expect(bad.overallValid).toBeFalsy();
    expect(bad.cognitive.hashMatches).toBeFalsy();

    const tamperedProv = { ...verifyFromReport(j), provenanceVideoHash: '00'.padEnd(64, '0') };
    const badSig = await (await ctx.post('/api/cil/flow/verify', { data: tamperedProv })).json();
    expect(badSig.provenance.signatureValid).toBeFalsy();
    await ctx.dispose();
  });
});
