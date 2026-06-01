/**
 * BNOS Commit 9b — UX test: Bottleneck Lens identifies worst stage.
 *
 * Verifies that the Bottleneck Lens highlights the slowest stage with the
 * `.worst` row class AND surfaces the worst-stage badge in its header.
 *
 * Test floor contribution: +1 of +6 for Commit 9b.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9b-bottleneck-worst';

test.describe('BNOS C9b — Bottleneck Lens worst-stage', () => {
  test('Bottleneck Lens marks the worst stage and shows the badge', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });
    const lens = page.locator('[data-bnos-lens-id="bottleneck"]');
    await expect(lens).toBeVisible();

    // Worst-stage badge in header
    await expect(lens.locator('header .worst')).toContainText(/worst/i);

    // At least one .worst row in the table body
    const worstRows = lens.locator('tr.worst');
    await expect(worstRows).toHaveCount(1);
  });
});
