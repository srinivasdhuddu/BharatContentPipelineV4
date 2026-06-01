/**
 * BNOS Commit 9c — UX test: Whisper rail receives a brain event via the
 * test hook and renders it.
 *
 * Verifies the SignalR-fed Whisper rail wiring without standing up a real
 * SignalR server. The injected Playwright hook (`window.__bcpBrainHub`)
 * exposes a deterministic seam used only by tests.
 *
 * Test floor contribution: +1 of +3 for Commit 9c.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9c-whisper-receive';

test.describe('BNOS C9c — Whisper rail receives BrainHub events', () => {
  test('pushTestEvent renders a whisper item with kind + payload', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));

    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    // Wait for the IDE shell to mount + the BrainHubClient test hook to install.
    await page.waitForSelector('[data-bnos-component="cinematic-ide-shell"]', { timeout: 15_000 });
    await page.waitForFunction(() => !!(window as any).__bcpBrainHub, null, { timeout: 15_000 });

    // Initially idle (no events received yet).
    const stream = page.locator('[data-bnos-stream="whisper"]');
    await expect(stream).toBeVisible();
    await expect(stream.locator('.whisper-empty')).toBeVisible();

    // Push a brain event via the test hook.
    await page.evaluate(() => (window as any).__bcpBrainHub.pushTestEvent({
      jobId: 'bnos-c9c-whisper-receive',
      kind: 'whisper',
      sequence: 1,
      payload: 'rerendering scene 3',
    }));

    const item = stream.locator('[data-bnos-event-kind="whisper"]');
    await expect(item).toBeVisible();
    await expect(item).toContainText('whisper');
    await expect(item).toContainText('rerendering scene 3');

    // The "idle" placeholder should have disappeared.
    await expect(stream.locator('.whisper-empty')).toHaveCount(0);

    expect(errors, `pageerror on /cinematic/${TEST_JOB_ID}: ${errors.join(' | ')}`).toEqual([]);
  });
});
