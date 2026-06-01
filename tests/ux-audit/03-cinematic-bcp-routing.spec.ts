/**
 * BNOS Commit 9a — UX test: all 7 bcp-* components route into the IDE shell.
 *
 * Verifies that the seven previously-unrouted cinematic components
 * (mode-picker, style-picker, asset-graph, timeline, worldstate-diff,
 * director-panel, webgpu-preview) are composed into the Lens grid at
 * `/cinematic/:jobId` and each renders its host element.
 *
 * Test floor contribution: +1 of +3 for Commit 9a.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9a-bcp-routing';

const EXPECTED_LENSES: ReadonlyArray<{ slot: string; selector: string; label: string }> = [
  { slot: 'mode',         selector: 'bcp-mode-picker',     label: 'ModePicker' },
  { slot: 'style',        selector: 'bcp-style-picker',    label: 'StylePicker' },
  { slot: 'worldstate',   selector: 'bcp-worldstate-diff', label: 'WorldStateDiff' },
  { slot: 'director',     selector: 'bcp-director-panel',  label: 'DirectorPanel' },
  { slot: 'asset-graph',  selector: 'bcp-asset-graph',     label: 'AssetGraph' },
  { slot: 'timeline',     selector: 'bcp-timeline',        label: 'Timeline' },
  { slot: 'preview',      selector: 'bcp-webgpu-preview',  label: 'WebGpuPreview' },
];

test.describe('BNOS C9a — bcp-* component routing into IDE shell', () => {
  test('all 7 previously-unrouted bcp-* components compose into the Lens grid', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    for (const lens of EXPECTED_LENSES) {
      const lensCard = page.locator(`[data-bnos-lens="${lens.slot}"]`);
      await expect(lensCard, `lens slot "${lens.slot}" missing in IDE shell`).toBeVisible();

      const host = lensCard.locator(lens.selector);
      await expect(host, `${lens.label} (${lens.selector}) did not render in slot "${lens.slot}"`).toHaveCount(1);
    }
  });
});
