/**
 * BNOS Commit 9c — UX test: when the BrainHub is not connected, the Lens
 * panel must continue to render the deterministic `STUB_LENS_SNAPSHOT`
 * (§I-2). Tests rely on this fallback so they never depend on a live
 * SignalR backend.
 *
 * Test floor contribution: +1 of +3 for Commit 9c.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9c-fallback';

test.describe('BNOS C9c — Offline BrainHub falls back to deterministic stub', () => {
  test('without lens-snapshot events, the 9 lens kinds still render from stub', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));

    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    await page.waitForSelector('[data-bnos-component="cinematic-ide-shell"]', { timeout: 15_000 });
    await page.waitForFunction(() => !!(window as any).__bcpBrainHub, null, { timeout: 15_000 });

    // Force the offline state explicitly so the rail label asserts hold.
    await page.evaluate(() => (window as any).__bcpBrainHub.setConnected(false));

    // Connection label reflects offline / stub.
    const connLabel = page.locator('[data-bnos-conn-state]');
    await expect(connLabel).toContainText(/Offline|stub|§I-2/i);

    // All 9 BNOS lens kinds remain rendered from the stub snapshot.
    for (const kind of ['mode', 'quality', 'risk', 'bottleneck', 'cluster',
                        'prewarm', 'budget', 'heatmap', 'action']) {
      const lens = page.locator(`[data-bnos-lens-id="${kind}"]`);
      await expect(lens, `lens kind=${kind} should render from stub`).toBeVisible();
    }

    expect(errors, `pageerror on /cinematic/${TEST_JOB_ID}: ${errors.join(' | ')}`).toEqual([]);
  });
});
