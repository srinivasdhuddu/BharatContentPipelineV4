/**
 * INNOVATION-LOCK Phase 3 Gate · 21-privacy-ledger
 *
 * Acceptance:
 *   (a) /api/innovation-lock/privacy/scopes returns the canonical 3 scopes
 *       (analytics:weekly, analytics:monthly, analytics:trending).
 *   (b) POST /release with a tight scope ('analytics:trending', eps_max=2.0)
 *       eventually freezes after enough charges; subsequent releases return
 *       Released=false, NaN noisyValue, ScopeSnapshot.Frozen=true.
 *   (c) Granted releases include a non-zero sigma + a VL.cog.privacy.insight
 *       reason; the per-scope EpsilonSpent is monotonically non-decreasing
 *       across calls until freeze.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 3 · 21 privacy ledger', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('scopes list canonical 3', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.get('/api/innovation-lock/privacy/scopes');
    expect(r.ok()).toBeTruthy();
    const j = await r.json();
    const ids = j.scopes.map((s: any) => s.scopeId).sort();
    expect(ids).toEqual(['analytics:monthly', 'analytics:trending', 'analytics:weekly']);
    await ctx.dispose();
  });

  test('release flow eventually freezes the trending scope', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    // Reset first so test is repeatable.
    await ctx.post('/api/innovation-lock/privacy/reset', { headers: { 'X-Test-Reset': '1' } });

    let frozen = false;
    let lastEps = 0;
    let releases = 0;
    for (let i = 0; i < 20 && !frozen; i++) {
      const r = await ctx.post('/api/innovation-lock/privacy/release', {
        data: {
          scopeId: 'analytics:trending',
          label: `trend-${i}`,
          trueValue: 1000 + i,
          l2Sensitivity: 1.0,
          epsilon: 0.5,
          delta: 1e-6,
        },
      });
      expect(r.ok()).toBeTruthy();
      const j = await r.json();
      if (j.released) {
        releases++;
        expect(j.sigma).toBeGreaterThan(0);
        expect(String(j.reason)).toContain('VL.cog.privacy.insight');
        expect(j.scopeSnapshot.epsilonSpent).toBeGreaterThanOrEqual(lastEps);
        lastEps = j.scopeSnapshot.epsilonSpent;
      }
      if (j.scopeSnapshot.frozen) {
        frozen = true;
        expect(j.released).toBe(false);
        expect(Number.isNaN(j.noisyValue) || j.noisyValue === null || isNaN(j.noisyValue)).toBeTruthy();
      }
    }
    expect(frozen).toBe(true);
    expect(releases).toBeGreaterThan(0);
    await ctx.dispose();
  });
});
