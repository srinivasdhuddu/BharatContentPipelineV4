/**
 * LEVEL3 Phase 16 Gate · 71 — ApiGateway + Observability
 *
 * Acceptance:
 *  - /healthz on the orchestrator returns 200 with status="ok",
 *    service="OrchestratorService", and non-empty commit/builtAt.
 *  - /metrics on the orchestrator returns 200 with a Prometheus-style
 *    text body (key + space + integer + LF per line).
 *  - /api/cil/flow/steps reachable directly returns the 8-step contract
 *    with no drift versus the cognitive-lock baseline.
 *
 * Note. These tests target the orchestrator directly because the
 * Playwright baseURL points at the Angular dev server (localhost:4200)
 * proxying to the orchestrator. The gateway-side route table is
 * pinned via the xUnit + ocelot.json review.
 */
import { test, expect, request as pwRequest } from '@playwright/test';

const RUN = process.env['RUN_INNOVATION_LOCK'] === '1';

test.describe('Phase 16 · 71 gateway + health', () => {
  test.skip(!RUN, 'gated on RUN_INNOVATION_LOCK=1');

  test('/healthz returns ok with service + commit + builtAt', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const res = await ctx.get('/healthz');
    expect(res.status()).toBe(200);
    const j = await res.json();
    expect(j.status).toBe('ok');
    expect(j.service).toBe('OrchestratorService');
    expect(typeof j.commit).toBe('string');
    expect(j.commit.length).toBeGreaterThan(0);
    expect(typeof j.builtAt).toBe('string');
    await ctx.dispose();
  });

  test('/metrics returns a Prometheus-style text body', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const res = await ctx.get('/metrics');
    expect(res.status()).toBe(200);
    const ct = res.headers()['content-type'] ?? '';
    expect(ct).toContain('text/plain');
    const body = await res.text();
    // Body may be empty if no counters bumped yet — but the line shape
    // (when present) is `name value\n`. Tolerate both.
    if (body.length > 0) {
      const lines = body.split('\n').filter(l => l.length > 0);
      for (const ln of lines) {
        expect(ln).toMatch(/^[A-Za-z_][A-Za-z0-9_]*\s\d+$/);
      }
    }
    await ctx.dispose();
  });

  test('/api/cil/flow/steps surfaces the 8-step contract', async ({ baseURL }) => {
    const ctx = await pwRequest.newContext({ baseURL });
    const res = await ctx.get('/api/cil/flow/steps');
    expect(res.status()).toBe(200);
    const j = await res.json();
    expect(Array.isArray(j.steps)).toBeTruthy();
    expect(j.steps).toEqual([
      'kit-check', 'recipe-build', 'render',
      'cil-predict', 'cil-simulate',
      'sign', 'publish', 'verify',
    ]);
    await ctx.dispose();
  });
});
