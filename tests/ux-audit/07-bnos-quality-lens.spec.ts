/**
 * BNOS Commit 9b — UX test: Quality Lens surfaces threshold failures.
 *
 * Verifies that the Quality Lens (which mirrors the BNOS03 measured-artifact
 * scores from Commit 8b) renders rows from the deterministic stub snapshot
 * AND visually flags rows where thresholdMet === false (CSS class `.fail`).
 *
 * Test floor contribution: +1 of +6 for Commit 9b.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9b-quality-fail';

test.describe('BNOS C9b — Quality Lens threshold failures', () => {
  test('Quality Lens highlights at least one failing scorer row', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });
    const lens = page.locator('[data-bnos-lens-id="quality"]');
    await expect(lens).toBeVisible();

    // Rows are rendered as <tr>; failing rows carry the `.fail` CSS class.
    const failingRows = lens.locator('tr.fail');
    await expect(failingRows.first()).toBeVisible();

    // Scorer names from BNOS03 surface set must be visible somewhere in the lens
    await expect(lens).toContainText(/clip|insightface|syncnet|brisque|aesthetic|phash/i);
  });
});
