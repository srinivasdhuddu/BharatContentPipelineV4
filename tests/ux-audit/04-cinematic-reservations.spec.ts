/**
 * BNOS Commit 9a — UX test: post-critic-review reservations are present.
 *
 * Verifies that the THREE zero-LOC reservations baked into Commit 9 are
 * present in the IDE shell so that Commits 13 / 14 / 15 can populate
 * them without re-decomposing the shell:
 *
 *   - IntentBadge placeholder in Spine header     (BNOS C13)
 *   - AudienceLens placeholder in Lens grid       (BNOS C14)
 *   - ThreadLens placeholder in Lens grid         (BNOS C15)
 *
 * Source of truth for these reservations:
 *   docs/CRITIC_RESPONSE_2026-05-02.md §5
 *
 * Test floor contribution: +1 of +3 for Commit 9a.
 */
import { test, expect } from '@playwright/test';

const TEST_JOB_ID = 'bnos-c9a-reservations';

test.describe('BNOS C9a — critic-review reservations in IDE shell', () => {
  test('IntentBadge placeholder is mounted in the Spine header (BNOS C13 reservation)', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    const spine = page.locator('[data-bnos-region="spine"]');
    const badge = spine.locator('[data-bnos-slot="intent-badge"]');

    await expect(badge, 'IntentBadge placeholder missing — BNOS C13 reservation broken').toHaveCount(1);
    await expect(badge).toContainText(/intent/i);
    await expect(badge.locator('.intent-badge')).toHaveAttribute('data-bnos-reservation', 'C13');
  });

  test('AudienceLens placeholder is mounted in the Lens grid (BNOS C14 reservation)', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    const lensGrid = page.locator('[data-bnos-region="lens-grid"]');
    const audienceLens = lensGrid.locator('[data-bnos-slot="audience-lens"]');

    await expect(audienceLens, 'AudienceLens placeholder missing — BNOS C14 reservation broken').toHaveCount(1);
    await expect(audienceLens).toContainText('Audience Lens');
    await expect(audienceLens).toContainText(/BNOS C14/);
  });

  test('ThreadLens placeholder is mounted in the Lens grid (BNOS C15 reservation)', async ({ page }) => {
    await page.goto(`/cinematic/${TEST_JOB_ID}`, { waitUntil: 'networkidle', timeout: 15_000 });

    const lensGrid = page.locator('[data-bnos-region="lens-grid"]');
    const threadLens = lensGrid.locator('[data-bnos-slot="thread-lens"]');

    await expect(threadLens, 'ThreadLens placeholder missing — BNOS C15 reservation broken').toHaveCount(1);
    await expect(threadLens).toContainText('Thread Lens');
    await expect(threadLens).toContainText(/BNOS C15/);
  });
});
