/**
 * INNOVATION-LOCK Phase 5 Gate · 40-3d-render + 41-3d-hybrid + 42-character-identity
 *
 * Acceptance:
 *   40 — POST /cinematic/plan returns mode='3d', non-empty manifestHash,
 *        4 shots each with shotType in {medium,close,wide,ots}, identityDriftMax=0.
 *   41 — Hybrid plan returns mode='3d+2.5d' AND a non-null backgroundParallaxHash.
 *        Same seed -> identical manifestHash; different seed -> different hash.
 *   42 — characters endpoint lists 12 identities; planning the same character
 *        across two distinct seeds keeps CharacterId stable across all shots
 *        (identity persistence).
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';
const PROMPTS = ['intro', 'body-a', 'body-b', 'outro'];
const SHOT_TYPES = ['medium', 'close', 'wide', 'ots'];

async function plan(ctx: any, body: any) {
  const r = await ctx.post('/api/innovation-lock/cinematic/plan', { data: body });
  expect(r.ok()).toBeTruthy();
  return r.json();
}

test.describe('Phase 5 · 40 3d render', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('plan returns 3d manifest with valid shot language', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const j = await plan(ctx, {
      jobId: 'p5-3d', seed: 4242, prompts: PROMPTS,
      archetype: 'scholar', outfit: 'modern', lightingName: 'three-point',
      hybrid: false, width: 320, height: 180, fps: 24,
    });
    expect(j.mode).toBe('3d');
    expect(j.manifestHash.length).toBeGreaterThan(32);
    expect(j.shots).toHaveLength(PROMPTS.length);
    for (const s of j.shots) expect(SHOT_TYPES).toContain(s.shotType);
    expect(j.identityDriftMax).toBe(0);
    await ctx.dispose();
  });
});

test.describe('Phase 5 · 41 3d/2.5d hybrid', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('hybrid plan embeds parallax background hash + is seed-deterministic', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const body = {
      jobId: 'p5-hyb', seed: 7777, prompts: PROMPTS,
      archetype: 'merchant', outfit: 'traditional', lightingName: 'golden-hour',
      hybrid: true, width: 320, height: 180, fps: 24,
    };
    const a = await plan(ctx, body);
    const b = await plan(ctx, body);
    const c = await plan(ctx, { ...body, seed: 9999 });
    expect(a.mode).toBe('3d+2.5d');
    expect(a.backgroundParallaxHash).toBeTruthy();
    expect(a.manifestHash).toBe(b.manifestHash);
    expect(a.manifestHash).not.toBe(c.manifestHash);
    await ctx.dispose();
  });
});

test.describe('Phase 5 · 42 character identity', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('registry lists 12 identities and plan persists single character across shots', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const r = await ctx.get('/api/innovation-lock/cinematic/characters');
    expect(r.ok()).toBeTruthy();
    const cat = await r.json();
    expect(cat.identities.length).toBe(12);

    const j1 = await plan(ctx, { jobId: 'p5-id', seed: 1, prompts: PROMPTS,
      archetype: 'athlete', outfit: 'uniform', lightingName: 'rim', hybrid: false });
    const j2 = await plan(ctx, { jobId: 'p5-id', seed: 99, prompts: PROMPTS,
      archetype: 'athlete', outfit: 'uniform', lightingName: 'rim', hybrid: false });
    for (const s of j1.shots) expect(s.characterId).toBe('athlete:uniform');
    for (const s of j2.shots) expect(s.characterId).toBe('athlete:uniform');
    expect(j1.identityDriftMax).toBe(0);
    expect(j2.identityDriftMax).toBe(0);
    await ctx.dispose();
  });
});
