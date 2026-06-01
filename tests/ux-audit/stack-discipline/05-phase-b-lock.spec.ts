/**
 * PHASE-B LOCK · Cinema-OS substrate Playwright fixture gate
 *
 * Phase B is **already shipped** in source code:
 *   - 5 enums (StoryCategory T1-T13, NativityLane × 17, OutputFormat F0-F30,
 *     DimensionalStyle × 8, PerformanceContractTag).
 *   - EnsEmotionalTensor (8 axes) + deterministic Sample(beatId, seed).
 *   - CinemaOsRequest signed record + Sign / Verify / TracePayload.
 *
 * This fixture pins the **enum-count contract** at the test layer so a future
 * refactor that drops/renames an enum value fails the lock.
 *
 * Skipped unless RUN_PHASE_B_LOCK=1.
 * Reason-trace Ns = cinema.phase-b.lock.
 */
import { test, expect } from '@playwright/test';
import * as fs from 'node:fs';
import * as path from 'node:path';

const RUN = process.env['RUN_PHASE_B_LOCK'] === '1';
const REPO_ROOT = path.resolve(__dirname, '..', '..', '..');
const CINEMA_V1 = path.join(REPO_ROOT, 'src', 'SharedLibrary', 'Intelligence', 'Cinema', 'V1');
const ENS_V1 = path.join(REPO_ROOT, 'src', 'SharedLibrary', 'Intelligence', 'Ens', 'V1');

function countEnumMembers(file: string, enumName: string): number {
  const text = fs.readFileSync(file, 'utf-8');
  const rx = new RegExp(`public\\s+enum\\s+${enumName}\\s*\\{([\\s\\S]*?)\\}`);
  const m = text.match(rx);
  if (!m) throw new Error(`cinema.phase-b.lock.enum-missing|${enumName}|${file}`);
  return m[1]
    .split(',')
    .map(l => l.trim())
    .filter(l => l.length > 0 && !l.startsWith('//'))
    .length;
}

test.describe('Phase B · Cinema-OS substrate lock', () => {
  test.skip(!RUN, 'gated on RUN_PHASE_B_LOCK=1');

  test('StoryCategory has exactly 13 members (T1-T13)', async () => {
    expect(countEnumMembers(path.join(CINEMA_V1, 'StoryCategory.cs'), 'StoryCategory')).toBe(13);
  });

  test('NativityLane has exactly 17 members (N01-N17)', async () => {
    expect(countEnumMembers(path.join(CINEMA_V1, 'NativityLane.cs'), 'NativityLane')).toBe(17);
  });

  test('OutputFormat has exactly 31 members (F0-F30)', async () => {
    expect(countEnumMembers(path.join(CINEMA_V1, 'OutputFormat.cs'), 'OutputFormat')).toBe(31);
  });

  test('DimensionalStyle has exactly 8 members', async () => {
    expect(countEnumMembers(path.join(CINEMA_V1, 'DimensionalStyle.cs'), 'DimensionalStyle')).toBe(8);
  });

  test('EnsEmotionalTensor record carries 8 emotional axes', async () => {
    const file = path.join(ENS_V1, 'EnsEmotionalTensor.cs');
    expect(fs.existsSync(file), 'cinema.phase-b.lock.tensor-missing').toBeTruthy();
    const text = fs.readFileSync(file, 'utf-8');
    const axes = ['Tension', 'Divinity', 'Grief', 'Intimacy', 'Awe', 'Fear', 'Hope', 'WarPressure'];
    for (const axis of axes) {
      expect(text, `cinema.phase-b.lock.axis-missing|${axis}`).toContain(`double ${axis}`);
    }
  });

  test('CinemaOsRequest record + signer present', async () => {
    expect(fs.existsSync(path.join(CINEMA_V1, 'CinemaOsRequest.cs')),
      'cinema.phase-b.lock.request-missing').toBeTruthy();
    expect(fs.existsSync(path.join(CINEMA_V1, 'CinemaOsRequestSigner.cs')),
      'cinema.phase-b.lock.signer-missing').toBeTruthy();
    const signer = fs.readFileSync(path.join(CINEMA_V1, 'CinemaOsRequestSigner.cs'), 'utf-8');
    expect(signer).toContain('public static CinemaOsRequest Sign(');
    expect(signer).toContain('public static bool Verify(');
    expect(signer).toContain('public static string TracePayload(');
  });
});
