/**
 * BNOS Commit 9b — UX test: all 9 BNOS Lenses render.
 *
 * Verifies that every lens in the locked BNOS Lens roster is mounted
 * inside the panel via its `data-bnos-lens-id` host attribute.
 *
 * Roster (locked): mode · quality · risk · bottleneck · cluster ·
 *                  prewarm · budget · heatmap · action.
 *
 * Test floor contribution: +1 of +6 for Commit 9b.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9b-nine-lenses';

const LENSES = [
  'mode', 'quality', 'risk', 'bottleneck', 'cluster',
  'prewarm', 'budget', 'heatmap', 'action',
] as const;

test.describe('BNOS C9b — 9 BNOS Lenses present', () => {
  test('all 9 locked BNOS Lenses render their host article inside the panel', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });
    const panel = page.locator('[data-bnos-region="bnos-lenses"]');
    await expect(panel).toBeVisible();

    for (const id of LENSES) {
      const lens = panel.locator(`[data-bnos-lens-id="${id}"]`);
      await expect(lens, `BNOS Lens "${id}" did not mount`).toHaveCount(1);
      await expect(lens, `BNOS Lens "${id}" not visible`).toBeVisible();
    }
  });
});
