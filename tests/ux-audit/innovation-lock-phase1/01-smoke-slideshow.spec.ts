/**
 * INNOVATION-LOCK Phase 1 Gate · 01-smoke-slideshow
 *
 * Acceptance: the Recipe Inspector route loads, renders shots, signature
 * badge, and reason groups from a live OrchestratorService.
 *
 * Gated on RUN_INNOVATION_LOCK=1 so it does not block CI when the dev
 * server is not running. Locally:
 *   $env:RUN_INNOVATION_LOCK=1; npx playwright test tests/ux-audit/innovation-lock-phase1
 */
import { test, expect } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 1 · 01 smoke', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('recipe inspector renders shots + signature + reasons', async ({ page }) => {
    const consoleErrors: string[] = [];
    page.on('pageerror', e => consoleErrors.push(e.message));

    await page.goto('/recipe-inspector?jobId=demo-job-001&seed=12345&language=hi');

    await expect(page.getByTestId('recipe-inspector-root')).toBeVisible();
    await expect(page.getByTestId('shots-section')).toBeVisible();
    await expect(page.getByTestId('reasons-section')).toBeVisible();
    await expect(page.getByTestId('signature-section')).toBeVisible();

    // At least 5 shots (the default 5-beat fixture).
    const shotItems = page.locator('[data-test^="shot-"]');
    await expect(shotItems).toHaveCount(5);

    expect(consoleErrors).toEqual([]);
  });
});
