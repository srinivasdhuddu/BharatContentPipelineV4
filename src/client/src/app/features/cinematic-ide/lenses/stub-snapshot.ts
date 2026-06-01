import { BnosLensesSnapshot } from './lens.types';

/**
 * BNOS Commit 9b — Deterministic stub snapshot for the BNOS Lens panel.
 *
 * Used until Commit 9c wires the SignalR BrainHub feed. The values below
 * are FROZEN and identical across runs to keep the IDE shell
 * deterministic + Playwright-stable.
 *
 * Rule: never read clock / random / env here. Same call → same bytes.
 */
export const STUB_LENS_SNAPSHOT = {
  mode: {
    current: 'cinematic',
    history: [
      { from: 'slideshow', to: 'cinematic', atSeconds: 12 },
    ],
  },
  quality: {
    rows: [
      { stage: 'voice',  scorerName: 'syncnet',    score: 0.71, threshold: 0.55, thresholdMet: true },
      { stage: 'voice',  scorerName: 'clip',       score: 0.58, threshold: 0.62, thresholdMet: false },
      { stage: 'render', scorerName: 'insightface',score: 0.84, threshold: 0.78, thresholdMet: true },
      { stage: 'render', scorerName: 'aesthetic',  score: 0.42, threshold: 0.45, thresholdMet: false },
    ],
  },
  risk: {
    rows: [
      { flag: 'identity-drift',     severity: 'medium',   likelihood: 0.45, description: 'Face embedding drift exceeds 0.18 between scenes 3 and 4.' },
      { flag: 'lipsync-drift',      severity: 'high',     likelihood: 0.62, description: 'SyncNet score below threshold on voice stage.' },
      { flag: 'phash-discontinuity',severity: 'low',      likelihood: 0.18, description: 'Single-frame perceptual-hash break at scene boundary.' },
    ],
  },
  bottleneck: {
    rows: [
      { stage: 'render',     queueDepth: 3, meanLatencyMs: 4200, p95LatencyMs: 7100 },
      { stage: 'voice',      queueDepth: 0, meanLatencyMs: 1100, p95LatencyMs: 1850 },
      { stage: 'translate',  queueDepth: 1, meanLatencyMs: 320,  p95LatencyMs: 540  },
    ],
    worstStage: 'render',
  },
  cluster: {
    nodes: [
      { id: 'fisherman',     label: 'Fisherman',     cluster: 'protagonists', weight: 0.95 },
      { id: 'wife',          label: 'Wife',          cluster: 'protagonists', weight: 0.70 },
      { id: 'storm',         label: 'Storm',         cluster: 'forces',       weight: 0.85 },
      { id: 'ocean',         label: 'Ocean',         cluster: 'forces',       weight: 0.90 },
      { id: 'boat',          label: 'Boat',          cluster: 'objects',      weight: 0.55 },
    ],
  },
  prewarm: {
    rows: [
      { assetKey: 'character/fisherman/identity-lock', category: 'character', readyAtSeconds: 0,  isReady: true  },
      { assetKey: 'environment/ocean/storm-variant',   category: 'environment', readyAtSeconds: 30, isReady: true  },
      { assetKey: 'sfx/thunder-roll',                  category: 'audio',     readyAtSeconds: 60, isReady: false },
    ],
    pendingCount: 1,
  },
  budget: {
    tokensSpent: 18420,
    tokensBudget: 25000,
    renderSecondsSpent: 142,
    renderSecondsBudget: 240,
  },
  heatmap: {
    bins: 10,
    lanes: 4,
    cells: [
      { binIndex: 0, laneIndex: 0, intensity: 0.20 },
      { binIndex: 1, laneIndex: 0, intensity: 0.45 },
      { binIndex: 2, laneIndex: 1, intensity: 0.65 },
      { binIndex: 3, laneIndex: 2, intensity: 0.85 },
      { binIndex: 4, laneIndex: 2, intensity: 0.95 },
      { binIndex: 5, laneIndex: 3, intensity: 0.55 },
      { binIndex: 6, laneIndex: 1, intensity: 0.40 },
      { binIndex: 7, laneIndex: 0, intensity: 0.30 },
      { binIndex: 8, laneIndex: 2, intensity: 0.70 },
      { binIndex: 9, laneIndex: 3, intensity: 0.25 },
    ],
  },
  action: {
    rows: [
      { id: 'a-001', kind: 'mutate',   reason: 'AdjustEnergyForIntent — stakes/tension mismatch (placeholder C13).', iteration: 1 },
      { id: 'a-002', kind: 'rerender', reason: 'voice stage failed clip threshold; rerender after lip-sync mutation.', iteration: 1 },
      { id: 'a-003', kind: 'review',   reason: 'unknown-validator label received — human eyes requested.',            iteration: 2 },
    ],
  },
} as const satisfies BnosLensesSnapshot;
