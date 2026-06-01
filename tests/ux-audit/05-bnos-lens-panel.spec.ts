/**
 * BNOS Commit 9b — UX test: BNOS Lens panel mounts.
 *
 * Verifies that the new BNOS Lens panel region is rendered inside the
 * Cinematic IDE shell and exposes the panel header.
 *
 * Test floor contribution: +1 of +6 for Commit 9b.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9b-panel-mount';

test.describe('BNOS C9b — BNOS Lens panel mount', () => {
  test('the bnos-lenses panel region is mounted inside the IDE shell', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));

    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    const panel = page.locator('[data-bnos-region="bnos-lenses"]');
    await expect(panel).toBeVisible();
    await expect(panel.locator('h2')).toHaveText(/BNOS Lenses/i);

    expect(errors, `pageerror on /cinematic/${TEST_JOB_ID}: ${errors.join(' | ')}`).toEqual([]);
  });
});
