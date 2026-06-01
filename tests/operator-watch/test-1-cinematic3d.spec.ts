/**
 * KAN-34 — Test 1: 3D (Cinematic3D) end-to-end with operator watch.
 *
 * Drives the live Cinema OS UX at /cinema-os, pins render-mode =
 * Cinematic3D and tier = CinemaX (PremiumLocal, laptop GPU), submits
 * a render, and captures evidence screenshots into ./screenshots/kan-34/.
 *
 * The Cinema OS shell (`runAnalyzeAndPlan`) auto-synthesises the
 * Krishna–Arjuna 6-beat dharma scene fixture defined in the test plan,
 * so the operator does not need to author beats manually.
 *
 * Outcomes captured:
 *   01-loaded.png       — fresh /cinema-os
 *   02-form-filled.png  — topic + duration + render mode = Cinematic3D
 *   03-plan.png         — shot plan after analyze
 *   04-render-click.png — render button clicked
 *   05-result.png       — render-result card OR honest failure stage
 *
 * The render request body posted to /api/firstmovie/render is also
 * captured to ./screenshots/kan-34/render-request.json for proof that
 * `engineOverride: "Cinematic3D"` flows through the dropdown correctly.
 */
import { test, expect, Page } from '@playwright/test';
import * as fs from 'node:fs';
import * as path from 'node:path';

const OUT = path.join(__dirname, 'screenshots', 'kan-34');
fs.mkdirSync(OUT, { recursive: true });

async function snap(page: Page, name: string) {
  const file = path.join(OUT, name);
  await page.screenshot({ path: file, fullPage: true });
  // eslint-disable-next-line no-console
  console.log(`[KAN-34] saved ${path.relative(process.cwd(), file)}`);
}

test('KAN-34 Test 1 — Cinematic3D end-to-end (operator-watch)', async ({ page }) => {
  // 0. Capture every /api/firstmovie/render request body for evidence.
  let renderBody: Record<string, unknown> | null = null;
  let renderResponse: { status: number; body: string } | null = null;
  page.on('request', (req) => {
    if (req.url().includes('/api/firstmovie/render') && req.method() === 'POST') {
      try { renderBody = JSON.parse(req.postData() ?? '{}'); } catch { renderBody = { _raw: req.postData() }; }
    }
  });
  page.on('response', async (res) => {
    if (res.url().includes('/api/firstmovie/render') && res.request().method() === 'POST') {
      try {
        renderResponse = { status: res.status(), body: await res.text() };
      } catch {
        renderResponse = { status: res.status(), body: '<unreadable>' };
      }
    }
  });

  // 1. Load /cinema-os fresh.
  await page.goto('/cinema-os', { waitUntil: 'networkidle' });
  await snap(page, '01-loaded.png');

  // 2. Set topic + duration + render mode = Cinematic3D + tier = CinemaX.
  const topic = page.locator('input[name="topic"]');
  await topic.fill('Krishna counsels Arjuna at Kurukshetra');

  const duration = page.locator('input[name="duration"]');
  await duration.fill('5');

  const renderModeSelect = page.locator('select[name="renderMode"]');
  await renderModeSelect.selectOption('Cinematic3D');

  // CinemaX tier (PremiumLocal — laptop GPU). FastPreview = Standard.
  const tierCinemaX = page.locator('input[name="tier"][value="CinemaX"]');
  if (await tierCinemaX.count()) await tierCinemaX.check();

  await snap(page, '02-form-filled.png');

  // 3. Submit Analyse + Plan; wait for either shot-plan-strip OR
  //    analyzer-graphs OR the render button to appear (defaults profile
  //    decides which surface). KAN-34: laptop defaults profile only
  //    renders analyzer-graphs + render button — no shot-plan-strip.
  await page.getByRole('button', { name: /^Analyse \+ Plan/i }).click();
  await Promise.race([
    page.locator('shot-plan-strip').waitFor({ state: 'visible', timeout: 5 * 60_000 }),
    page.locator('analyzer-graphs').waitFor({ state: 'visible', timeout: 5 * 60_000 }),
    page.getByRole('button', { name: /^Render with /i }).waitFor({ state: 'visible', timeout: 5 * 60_000 }),
    page.locator('p.error').waitFor({ state: 'visible', timeout: 5 * 60_000 }),
  ]);
  await snap(page, '03-plan.png');

  const errorBefore = await page.locator('p.error').textContent().catch(() => null);
  if (errorBefore && errorBefore.trim().length > 0) {
    fs.writeFileSync(path.join(OUT, 'analyze-error.txt'), errorBefore);
    // Honest fail surface — exit so the screenshot tells the operator the truth.
    test.info().attach('analyze-error', { body: errorBefore, contentType: 'text/plain' });
    throw new Error(`Analyse + Plan stage failed honestly: ${errorBefore}`);
  }

  // 4. Click Render with Cinematic3D.
  const renderBtn = page.getByRole('button', { name: /^Render with /i });
  await renderBtn.waitFor({ state: 'visible' });
  // Re-pin render mode (the form may have reset on plan generation).
  await renderModeSelect.selectOption('Cinematic3D');
  await snap(page, '04-render-click.png');
  await renderBtn.click();

  // 5. Wait for either render-result or phase-y-notice or error.
  await Promise.race([
    page.locator('p.render-result').waitFor({ state: 'visible', timeout: 18 * 60_000 }),
    page.locator('div.phase-y-notice').waitFor({ state: 'visible', timeout: 18 * 60_000 }),
    page.locator('p.error').waitFor({ state: 'visible', timeout: 18 * 60_000 }),
  ]);
  await snap(page, '05-result.png');

  // 6. Persist captured request/response bodies for Jira evidence.
  if (renderBody) {
    fs.writeFileSync(path.join(OUT, 'render-request.json'), JSON.stringify(renderBody, null, 2));
  }
  if (renderResponse) {
    fs.writeFileSync(
      path.join(OUT, 'render-response.json'),
      JSON.stringify(renderResponse, null, 2),
    );
  }

  // 7. Surface the render-result text into a sidecar file for operator review.
  const resultText = (await page.locator('p.render-result').textContent().catch(() => null)) ?? '';
  const phaseYText = (await page.locator('div.phase-y-notice').textContent().catch(() => null)) ?? '';
  const errorText = (await page.locator('p.error').textContent().catch(() => null)) ?? '';
  fs.writeFileSync(
    path.join(OUT, 'verdict.txt'),
    [
      '=== KAN-34 Test 1 — Cinematic3D operator-watch verdict ===',
      `render-result: ${resultText.trim()}`,
      `phase-y:       ${phaseYText.trim()}`,
      `error:         ${errorText.trim()}`,
      `request body: ${JSON.stringify(renderBody)}`,
      `response:     ${renderResponse ? `HTTP ${renderResponse.status}` : '<none>'}`,
    ].join('\n'),
  );

  // 8. The story DoD requires honest output — assert at least one of the
  //    three result surfaces fired.
  expect(resultText + phaseYText + errorText).not.toBe('');

  // 9. The dropdown engineOverride contract from KAN-29 must have flowed.
  expect(renderBody).not.toBeNull();
  expect(renderBody!['engineOverride']).toBe('Cinematic3D');
});
