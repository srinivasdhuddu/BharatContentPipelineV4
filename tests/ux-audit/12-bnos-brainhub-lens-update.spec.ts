/**
 * BNOS Commit 9c — UX test: a `lens-snapshot` brain event re-drives the
 * BNOS Lens panel, replacing the deterministic stub.
 *
 * Test floor contribution: +1 of +3 for Commit 9c.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9c-lens-update';

test.describe('BNOS C9c — Lens panel updates on lens-snapshot event', () => {
  test('a lens-snapshot event flows into the Mode lens render', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));

    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    await page.waitForSelector('[data-bnos-component="cinematic-ide-shell"]', { timeout: 15_000 });
    await page.waitForFunction(() => !!(window as any).__bcpBrainHub, null, { timeout: 15_000 });

    // Push a lens-snapshot event with a recognisable Mode lens value.
    await page.evaluate(() => (window as any).__bcpBrainHub.pushTestEvent({
      jobId: 'bnos-c9c-lens-update',
      kind: 'lens-snapshot',
      sequence: 1,
      payload: {
        mode: { current: 'BRAINHUB-LIVE', history: [] },
        quality: null,
        risk: null,
        bottleneck: null,
        cluster: null,
        prewarm: null,
        budget: null,
        heatmap: null,
        action: null,
      },
    }));

    const modeLens = page.locator('[data-bnos-lens-id="mode"]');
    await expect(modeLens).toBeVisible();
    await expect(modeLens).toContainText('BRAINHUB-LIVE');

    expect(errors, `pageerror on /cinematic/${TEST_JOB_ID}: ${errors.join(' | ')}`).toEqual([]);
  });
});
