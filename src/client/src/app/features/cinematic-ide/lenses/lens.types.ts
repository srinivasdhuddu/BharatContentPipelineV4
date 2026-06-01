/**
 * BNOS Commit 9b — BNOS Lens shared types.
 *
 * Each of the 9 BNOS Lenses (Mode · Quality · Risk · Bottleneck · Cluster ·
 * Prewarm · Budget · Heatmap · Action) is a pure presentational Angular
 * component that consumes a snapshot Input. No HTTP, no signals-from-services,
 * no time-of-day — keeps the lens pane deterministic and testable.
 *
 * Real data feeds will arrive in:
 *   - Commit 9c (SignalR BrainHub) for live updates
 *   - Commit 13 (Intent), 14 (Audience), 15 (Memory) for new feed sources
 *   - Commit 16 (Causal Entity) for influence-based lens overlays
 *
 * Contract rule: snapshots are byte-identical for the same NarrativePlan +
 * iteration tuple. Components MUST NOT mutate the input.
 */

/** Render mode currently locked for the job. */
export type RenderMode = 'slideshow' | 'cinematic' | 'both';

export interface ModeLensSnapshot {
  current: RenderMode;
  /** Transitions taken so far (oldest → newest). */
  history: ReadonlyArray<{ from: RenderMode; to: RenderMode; atSeconds: number }>;
}

/** Measured artifact score per stage — wire shape mirrors intel.MeasuredArtifactScores (BNOS03). */
export interface QualityLensRow {
  stage: string;
  scorerName: string;       // 'clip' | 'insightface' | 'syncnet' | 'brisque' | 'aesthetic' | 'phash'
  score: number;            // 0..1
  threshold: number;        // 0..1
  thresholdMet: boolean;
}
export interface QualityLensSnapshot { rows: ReadonlyArray<QualityLensRow>; }

export type RiskSeverity = 'low' | 'medium' | 'high' | 'critical';
export interface RiskLensRow {
  flag: string;
  severity: RiskSeverity;
  likelihood: number;       // 0..1
  description: string;
}
export interface RiskLensSnapshot { rows: ReadonlyArray<RiskLensRow>; }

export interface BottleneckLensRow {
  stage: string;
  queueDepth: number;
  meanLatencyMs: number;
  p95LatencyMs: number;
}
export interface BottleneckLensSnapshot {
  rows: ReadonlyArray<BottleneckLensRow>;
  /** Stage name with the worst p95 — null if no rows. */
  worstStage: string | null;
}

export interface ClusterLensNode {
  id: string;
  label: string;
  cluster: string;          // cluster identifier
  weight: number;           // 0..1
}
export interface ClusterLensSnapshot { nodes: ReadonlyArray<ClusterLensNode>; }

export interface PrewarmLensRow {
  assetKey: string;
  category: string;
  readyAtSeconds: number;
  /** True when the asset's render-by deadline has elapsed and it is staged. */
  isReady: boolean;
}
export interface PrewarmLensSnapshot {
  rows: ReadonlyArray<PrewarmLensRow>;
  /** Count of rows where !isReady. */
  pendingCount: number;
}

export interface BudgetLensSnapshot {
  tokensSpent: number;
  tokensBudget: number;
  renderSecondsSpent: number;
  renderSecondsBudget: number;
}

export interface HeatmapCell {
  binIndex: number;        // x-bin
  laneIndex: number;       // y-lane
  intensity: number;       // 0..1
}
export interface HeatmapLensSnapshot {
  bins: number;
  lanes: number;
  cells: ReadonlyArray<HeatmapCell>;
}

export type ActionKind = 'mutate' | 'review' | 'rerender' | 'park';
export interface ActionLensRow {
  id: string;
  kind: ActionKind;
  reason: string;
  iteration: number;
}
export interface ActionLensSnapshot { rows: ReadonlyArray<ActionLensRow>; }

/**
 * Composite snapshot consumed by `BnosLensesPanelComponent`. Each field maps
 * 1:1 to a single Lens component. Fields are nullable so the panel can render
 * even when a feed is offline (component renders an explicit "no data" state).
 */
export interface BnosLensesSnapshot {
  mode: ModeLensSnapshot | null;
  quality: QualityLensSnapshot | null;
  risk: RiskLensSnapshot | null;
  bottleneck: BottleneckLensSnapshot | null;
  cluster: ClusterLensSnapshot | null;
  prewarm: PrewarmLensSnapshot | null;
  budget: BudgetLensSnapshot | null;
  heatmap: HeatmapLensSnapshot | null;
  action: ActionLensSnapshot | null;
}

/** Locked enumeration of the 9 BNOS Lenses — index used by tests + tab order. */
export const BNOS_LENS_IDS = [
  'mode',
  'quality',
  'risk',
  'bottleneck',
  'cluster',
  'prewarm',
  'budget',
  'heatmap',
  'action',
] as const;
export type BnosLensId = typeof BNOS_LENS_IDS[number];
