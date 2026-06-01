/**
 * INNOVATION-LOCK Phase 1 Gate · 04-recipe-signed
 *
 * Acceptance:
 *   (a) /api/innovation-lock/slideshow/verify returns valid=true,
 *   (b) the inspector UI renders the "RSA-signed · verified" badge,
 *   (c) tampering with the recipe (changing the seed but reusing
 *       another job's signature would fail) is implicitly proven by
 *       SlideshowSagaDeterminismTests.Tampered_Recipe_Fails_Verification
 *       in-process; this gate proves the happy path on the wire.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 1 · 04 recipe signed', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('verify endpoint returns valid=true', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.get('/api/innovation-lock/slideshow/verify?jobId=sig-001&seed=12345&language=hi');
    expect(r.ok()).toBeTruthy();
    const j = await r.json();
    expect(j.valid).toBe(true);
    expect(j.shotCount).toBeGreaterThan(0);
    expect(j.contentHash).toMatch(/^[0-9A-F]+$/);
    expect(j.signatureHex).toMatch(/^[0-9A-F]+$/);
    expect(j.reasonNamespaces.every((n: string) => n.startsWith('VL.cog.'))).toBe(true);
    await ctx.dispose();
  });

  test('UI surfaces signature-verified badge', async ({ page }) => {
    await page.goto('/recipe-inspector?jobId=sig-001&seed=12345&language=hi');
    await expect(page.getByTestId('signature-badge-valid')).toBeVisible({ timeout: 10_000 });
    await expect(page.getByTestId('content-hash')).not.toBeEmpty();
    await expect(page.getByTestId('signature-hex')).not.toBeEmpty();
  });
});
