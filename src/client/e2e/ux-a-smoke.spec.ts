/**
 * UX.A.9 — Live smoke test (Playwright).
 *
 * Skeleton — gates on RUN_UXA_SMOKE=1 (mirrors WIRE/RELI/DATA pattern).
 * Full implementation lands once UX.A.0–8 are merged into `main` and the
 * Angular dev-server runs against a live OrchestratorService.
 *
 * Acceptance gates:
 *   1. Open `/`            → Dashboard renders, no console errors.
 *   2. Theme switcher      → Light/Dark/System cycle the `data-theme` attribute on <html>.
 *   3. Nav tree            → Every NAV_TREE leaf navigates without 404.
 *   4. State primitives    → Trigger an artificial 500 on /api/jobs and assert
 *                            <bharat-error-boundary> renders with a Retry button.
 *   5. SignalR fan-out     → Open two tabs, post a job via /api/jobs, observe
 *                            JobStateChanged / RenderProgress events streaming in
 *                            both tabs within 2 s.
 */
import { test, expect } from '@playwright/test';

const RUN = process.env.RUN_UXA_SMOKE === '1';

test.describe('UX.A live smoke', () => {
  test.skip(!RUN, 'gated on RUN_UXA_SMOKE=1');

  test('dashboard loads with no console errors', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto('/');
    await expect(page.getByText(/Bharat Content Pipeline/i)).toBeVisible();
    expect(errors).toEqual([]);
  });

  test('theme toggle flips data-theme', async ({ page }) => {
    await page.goto('/');
    await page.getByRole('radio', { name: 'Light' }).click();
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'light');
    await page.getByRole('radio', { name: 'Dark' }).click();
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  });

  // Remaining gates (3) (4) (5) added alongside RM.0 + AI.0 when real services exist.
});
