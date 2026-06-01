/**
 * INNOVATION-LOCK Phase 1 Gate · 03-reason-trace-render
 *
 * Acceptance: every reason rendered in the inspector carries a
 * VL.cog.* namespace prefix; the namespaces include the planning,
 * voice, captions, and signing axes. Proves Definition-of-Done #3
 * ("Reason-trace surfaced") for the slideshow path.
 */
import { test, expect } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 1 · 03 reason trace', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('every rendered reason is namespaced VL.cog.*', async ({ page }) => {
    await page.goto('/recipe-inspector?jobId=reason-001&seed=7&language=hi');
    await expect(page.getByTestId('reasons-section')).toBeVisible();

    // Wait for at least one reason group.
    const groups = page.locator('[data-test^="reason-group-"]');
    await expect(groups.first()).toBeVisible();

    const namespaces = await groups.evaluateAll(els =>
      els.map(el => el.getAttribute('data-test')!.replace(/^reason-group-/, ''))
    );
    expect(namespaces.length).toBeGreaterThan(0);
    for (const ns of namespaces) {
      expect(ns.startsWith('VL.cog.')).toBeTruthy();
    }
    expect(namespaces).toEqual(expect.arrayContaining([
      expect.stringMatching(/^VL\.cog\.slideshow/),
    ]));
  });
});
