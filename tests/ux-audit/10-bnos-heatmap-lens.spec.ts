/**
 * BNOS Commit 9b — UX test: Heatmap Lens renders SVG cells deterministically.
 *
 * Verifies that the Heatmap Lens renders an <svg> with one <rect> per cell
 * from the deterministic stub snapshot. Stub has 10 cells.
 *
 * Test floor contribution: +1 of +6 for Commit 9b.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9b-heatmap-cells';

const EXPECTED_CELLS_FROM_STUB = 10;

test.describe('BNOS C9b — Heatmap Lens deterministic render', () => {
  test('Heatmap Lens renders the expected number of SVG rects from the stub', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });
    const lens = page.locator('[data-bnos-lens-id="heatmap"]');
    await expect(lens).toBeVisible();

    const cells = lens.locator('svg rect');
    await expect(cells).toHaveCount(EXPECTED_CELLS_FROM_STUB);
  });
});
