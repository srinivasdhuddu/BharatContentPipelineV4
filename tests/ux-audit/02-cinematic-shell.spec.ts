/**
 * BNOS Commit 9a — UX test: Cinematic IDE shell loads.
 *
 * Verifies that navigating to `/cinematic/:jobId` loads the shell layout
 * with all three regions (spine / whisper rail / lens grid) present and
 * the route resolves the jobId param correctly.
 *
 * Test floor contribution: +1 of +3 for Commit 9a.
 *
 * NOTE: requires the Angular dev server on http://localhost:4200.
 *       Run with `npx playwright test 02-cinematic-shell.spec.ts`.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9a-smoke';

test.describe('BNOS C9a — Cinematic IDE shell', () => {
  test('shell loads at /cinematic/:jobId with all three regions present', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));

    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    // Spine header present
    const spine = page.locator('[data-bnos-region="spine"]');
    await expect(spine).toBeVisible();
    await expect(spine).toContainText('Cinematic IDE');
    await expect(spine).toContainText(TEST_JOB_ID);

    // Whisper rail present (placeholder until C9c wires SignalR)
    const whisper = page.locator('[data-bnos-region="whisper-rail"]');
    await expect(whisper).toBeVisible();
    await expect(whisper).toContainText('Whisper');

    // Lens grid present
    const lensGrid = page.locator('[data-bnos-region="lens-grid"]');
    await expect(lensGrid).toBeVisible();

    expect(errors, `pageerror on /cinematic/${TEST_JOB_ID}: ${errors.join(' | ')}`).toEqual([]);
  });
});
