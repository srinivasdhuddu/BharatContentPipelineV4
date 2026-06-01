/**
 * KAN-29 (Story 5) — Cinema OS render-mode dropdown E2E wiring smoke.
 *
 * Skeleton — gated on `RUN_KAN29_E2E=1`. The full implementation runs
 * against a live OrchestratorService + Angular dev-server. The deterministic
 * contract (RenderMode → engineOverride payload string) is unit-tested on
 * the .NET side via FirstMovieEngineOverrideTests; this file asserts the
 * UX click path produces the expected request body shape.
 *
 * Acceptance gates:
 *   1. Open /cinema-os, pick "Cinematic3D" in the render-mode dropdown,
 *      click Render — request body to /api/firstmovie/render carries
 *      `engineOverride: "Cinematic3D"`.
 *   2. Pick "Auto" — request body has no `engineOverride` key (director
 *      plan stands).
 *   3. Pick "Hybrid" — request body has no `engineOverride` key (per-beat
 *      mix stands; future per-beat pins flow via `engineOverrides` map).
 *   4. The resulting manifest's `plan.shots[].engine` matches the override
 *      and is surfaced back in the provenance card.
 */
import { test, expect } from '@playwright/test';

const RUN = process.env.RUN_KAN29_E2E === '1';

test.describe('KAN-29 render-mode dropdown E2E', () => {
  test.skip(!RUN, 'gated on RUN_KAN29_E2E=1');

  test('Cinematic3D dropdown selection POSTs engineOverride: Cinematic3D', async ({ page }) => {
    await page.goto('/cinema-os');

    let renderBody: Record<string, unknown> | null = null;
    await page.route('**/api/firstmovie/render', async (route) => {
      const req = route.request();
      renderBody = JSON.parse(req.postData() ?? '{}');
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ success: true, manifestPath: '', videoPath: null, renderElapsedSec: 0 })
      });
    });

    await page.getByRole('combobox', { name: /render mode/i }).selectOption('Cinematic3D');
    await page.getByRole('button', { name: /^render/i }).click();

    await expect.poll(() => renderBody, { timeout: 5000 }).not.toBeNull();
    expect(renderBody!['engineOverride']).toBe('Cinematic3D');
  });

  test('Auto and Hybrid dropdown values send no engineOverride', async ({ page }) => {
    await page.goto('/cinema-os');
    let renderBody: Record<string, unknown> | null = null;
    await page.route('**/api/firstmovie/render', async (route) => {
      renderBody = JSON.parse(route.request().postData() ?? '{}');
      await route.fulfill({ status: 200, contentType: 'application/json', body: '{"success":true}' });
    });

    for (const mode of ['Auto', 'Hybrid']) {
      renderBody = null;
      await page.getByRole('combobox', { name: /render mode/i }).selectOption(mode);
      await page.getByRole('button', { name: /^render/i }).click();
      await expect.poll(() => renderBody).not.toBeNull();
      expect(renderBody!['engineOverride']).toBeUndefined();
    }
  });
});
