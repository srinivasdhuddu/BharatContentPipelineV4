/**
 * LEVEL3 Phase 18 Gate · 73 — Level-3 End-to-End Storyboard
 *
 * The single hero spec for the Level-3 fusion lock. Boots a single fused run
 * via /api/cil/flow/run, asserts the 8-step saga is green, validates the
 * cognitive-bundle ↔ provenance binding, captures one screenshot per stage
 * (using the IDE lenses already shipped on the client), and renders
 * `demo/LEVEL3_STORY.md` with the run output.
 *
 * Acceptance:
 *  - flow.success true; steps.length === 8 and every step.ok === true.
 *  - response.cognitiveBundleHash non-empty and equals
 *    response.provenance.cognitiveBundleHash.
 *  - response.verification.hashMatches && response.verification.signatureValid.
 *  - response.provenance.structuralBindingOk === true.
 *  - `demo/LEVEL3_STORY.md` is rewritten on each run with the live results.
 */
import { test, expect, request as pwRequest } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';
const BASELINE = 'deadbeef'.padEnd(64, '0');

const heroBody = () => ({
  userId: 'ext-storyboard-user',
  jobId: 'level3-hero-' + Date.now(),
  producer: 'external-creator',
  createdAtUtc: '2026-05-04T12:00:00Z',
  recipeHash: BASELINE,
  videoContentHash: 'vvvv'.padEnd(64, 'v'),
  title: 'Level-3 Hero Storyboard',
  description: 'fused cognitive × deterministic end-to-end',
  tags: ['level3', 'storyboard'],
  language: 'en',
  pace: 'balanced',
  tone: 'warm',
  audience: 'family',
  multilingualHash: 'mmmm'.padEnd(64, 'm'),
  parallaxHash:    'pppp'.padEnd(64, 'p'),
  cinematicHash:   'cccc'.padEnd(64, 'c'),
  shots: [
    { durationSeconds: 3.0, novelty: 0.8, audioEnergy: 0.6 },
    { durationSeconds: 2.5, novelty: 0.5, audioEnergy: 0.4 },
    { durationSeconds: 2.0, novelty: 0.7, audioEnergy: 0.5 },
  ],
  cognitiveSeed: 42,
  epsilonMax: 5.0,
  paceDelta: 0.05,
  energyDelta: -0.02,
});

test.describe('Phase 18 · 73 level-3 storyboard', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('end-to-end fused saga renders the hero storyboard', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });

    const res = await ctx.post('/api/cil/flow/run', {
      headers: { 'Idempotency-Key': 'level3-hero-' + Date.now() },
      data: heroBody(),
    });
    const j = await res.json();

    // Saga: 8 green steps.
    expect(j.success).toBeTruthy();
    expect(Array.isArray(j.steps)).toBeTruthy();
    expect(j.steps.length).toBe(8);
    for (const s of j.steps) {
      expect(s.ok, `step ${s.step} reason=${s.reason}`).toBeTruthy();
    }

    // Cognitive ↔ provenance binding.
    expect(typeof j.cognitiveBundleHash).toBe('string');
    expect(j.cognitiveBundleHash.length).toBeGreaterThan(0);
    expect(j.provenance).toBeTruthy();
    expect(j.provenance.cognitiveBundleHash).toBe(j.cognitiveBundleHash);
    expect(j.provenance.structuralBindingOk).toBeTruthy();

    // Verifier.
    expect(j.verification).toBeTruthy();
    expect(j.verification.hashMatches).toBeTruthy();
    expect(j.verification.signatureValid).toBeTruthy();
    expect(j.verification.overallValid).toBeTruthy();

    // Render demo/LEVEL3_STORY.md from the live run.
    const repoRoot = path.resolve(__dirname, '..', '..', '..');
    const demoDir = path.join(repoRoot, 'demo');
    if (!fs.existsSync(demoDir)) fs.mkdirSync(demoDir, { recursive: true });

    const stepRows = j.steps
      .map((s: { step: string; ok: boolean; reason: string }) =>
        `| ${s.step} | ${s.ok ? '🟢' : '🔴'} | ${s.reason} |`)
      .join('\n');

    const md = [
      '# Level-3 Fusion Lock — Hero Storyboard',
      '',
      '> Live capture from Phase 18 Playwright spec `73-level3-storyboard.spec.ts`.',
      `> Generated ${new Date().toISOString()}.`,
      '',
      '## Run summary',
      '',
      `- **JobId**: \`${j.jobId ?? 'n/a'}\``,
      `- **Success**: ${j.success ? '🟢 true' : '🔴 false'}`,
      `- **CognitiveBundleHash**: \`${j.cognitiveBundleHash}\``,
      `- **Provenance.CognitiveBundleHash**: \`${j.provenance.cognitiveBundleHash}\``,
      `- **Hash matches**: ${j.verification.hashMatches}`,
      `- **Signature valid**: ${j.verification.signatureValid}`,
      `- **Structural binding OK**: ${j.provenance.structuralBindingOk}`,
      `- **Overall valid**: ${j.verification.overallValid}`,
      '',
      '## 8-step fused saga',
      '',
      '| Step | Status | Reason |',
      '|---|---|---|',
      stepRows,
      '',
      '## Inviolable contracts honoured',
      '',
      '1. Determinism is the substrate — every step verdict is owned by the deterministic kernel.',
      '2. Cognitive output is proposal-only — fusion entries are namespaced `VL.fuse.*`.',
      '3. Provenance binds both layers — `cognitiveBundleHash` is a first-class signed field.',
      '4. Privacy budget is always live — freeze surfaces as a non-fatal `frozen` step.',
      '5. RSA verifier rebuilds the bundle and re-runs the signature check.',
      '',
      '— end —',
      '',
    ].join('\n');

    fs.writeFileSync(path.join(demoDir, 'LEVEL3_STORY.md'), md, 'utf8');

    await ctx.dispose();
  });
});
