// BNOS Phase J-1 — Decision Explainer service.
//
// The shared host that any decision card in any persona surface can call to
// open the right-hand "explain" drawer with the full audit trail behind a
// number. This is the falsifiability primitive of the IDE — every numeric
// output (cluster score, prewarm rank, fused-action weight, mode-fit, etc.)
// becomes one click away from its inputs, algorithm, ADR reference, and the
// xUnit test that locks its contract.
//
// Phase J-1 ships only the host signal + the descriptor schema. The drawer
// itself is rendered by DecisionExplainerComponent (sibling file). Phases
// J-2..J-6 land the per-primitive payloads.

import { Injectable, signal } from '@angular/core';

export interface ExplainerCompositionStep {
  readonly label: string;       // e.g. "5.4 Detect"
  readonly file?: string;       // workspace-relative path
  readonly note?: string;       // free-text reasoning chip
}

export interface ExplainerInputs {
  readonly label: string;
  readonly value: unknown;
}

export interface ExplainerLink {
  readonly label: string;
  readonly href: string;
  readonly kind: 'adr' | 'test' | 'source' | 'doc';
}

export interface DecisionExplainer {
  readonly title: string;
  readonly summary: string;
  readonly compositionPath: readonly ExplainerCompositionStep[];
  readonly inputs: readonly ExplainerInputs[];
  readonly reasoningChips: readonly string[];
  readonly links: readonly ExplainerLink[];
  /** Optional Mermaid diagram source. Rendered lazily by the drawer. */
  readonly mermaid?: string;
}

@Injectable({ providedIn: 'root' })
export class DecisionExplainerService {
  /** Currently-displayed explainer, or null when the drawer is closed. */
  readonly active = signal<DecisionExplainer | null>(null);

  open(explainer: DecisionExplainer): void {
    this.active.set(explainer);
  }

  close(): void {
    this.active.set(null);
  }
}
