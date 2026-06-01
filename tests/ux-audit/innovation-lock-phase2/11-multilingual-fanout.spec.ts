/**
 * INNOVATION-LOCK Phase 2 Gate · 11-multilingual-fanout
 *
 * Acceptance:
 *   (a) /api/innovation-lock/multilingual/recipe with primary=hi&additional=ta,en
 *       returns 3 perLanguage entries each with non-empty contentHash + signature.
 *   (b) two consecutive calls produce identical bundleHash + bundleSignature.
 *   (c) /api/innovation-lock/multilingual/verify reports bundleValid=true,
 *       every per-language signature valid, and lipsyncWithinGate=true
 *       (i.e. RMS coverage error <= 80 ms across all 7 Indic languages
 *       satisfies DoD #4 "lipsync within tolerance").
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 2 · 11 multilingual fan-out', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('three-language bundle is deterministic and signed', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const url = '/api/innovation-lock/multilingual/recipe?jobId=ml-pw-001&seed=12345&primary=hi&additional=ta,en';

    const r1 = await ctx.get(url);
    const r2 = await ctx.get(url);
    expect(r1.ok()).toBeTruthy();
    expect(r2.ok()).toBeTruthy();
    const j1 = await r1.json();
    const j2 = await r2.json();

    expect(j1.perLanguage).toHaveLength(3);
    expect(j1.languages).toEqual(['hi', 'ta', 'en']);
    expect(j1.bundleHashBlake2b).toBe(j2.bundleHashBlake2b);
    expect(j1.bundleSignatureHex).toBe(j2.bundleSignatureHex);
    for (const p of j1.perLanguage) {
      expect(p.contentHashBlake2b).toMatch(/^[0-9A-F]+$/);
      expect(p.signatureHex).toMatch(/^[0-9A-F]+$/);
    }

    await ctx.dispose();
  });

  test('verify endpoint reports bundle + per-language valid + lipsync within gate', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const url = '/api/innovation-lock/multilingual/verify?jobId=ml-pw-002&seed=42&primary=hi&additional=ta,te,kn,mr,bn,en';
    const r = await ctx.get(url);
    expect(r.ok()).toBeTruthy();
    const j = await r.json();
    expect(j.bundleValid).toBe(true);
    for (const lang of ['hi', 'ta', 'te', 'kn', 'mr', 'bn', 'en']) {
      expect(j.perLangValid[lang]).toBe(true);
    }
    expect(j.lipsyncWithinGate).toBe(true);
    expect(j.lipsyncRmsSeconds).toBeLessThanOrEqual(0.080);
    await ctx.dispose();
  });
});
