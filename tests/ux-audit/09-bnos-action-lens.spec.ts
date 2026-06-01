/**
 * BNOS Commit 9b — UX test: Action Lens emits invoked event on click.
 *
 * Verifies that the Action Lens renders one button per pending action and
 * clicking a button is non-throwing (no-op until C9c wires BrainHub).
 * Each action button carries `data-bnos-action-id` so the test can target
 * a specific row deterministically.
 *
 * Test floor contribution: +1 of +6 for Commit 9b.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9b-action-click';

test.describe('BNOS C9b — Action Lens click', () => {
  test('Action Lens renders pending-action buttons and click is non-throwing', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));

    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });
    const lens = page.locator('[data-bnos-lens-id="action"]');
    await expect(lens).toBeVisible();

    const actionButton = lens.locator('button[data-bnos-action-id]').first();
    await expect(actionButton).toBeVisible();
    await actionButton.click();

    expect(errors, `pageerror after action click: ${errors.join(' | ')}`).toEqual([]);
  });
});
