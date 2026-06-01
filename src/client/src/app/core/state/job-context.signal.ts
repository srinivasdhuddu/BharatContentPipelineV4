// UX.A.7 — Job-context signal store.
//
// Every Lab / Studio page reads the active job from these signals so behaviour
// stays consistent across deep-linked URLs and tab switches.
import { Injectable, computed, signal } from '@angular/core';

export interface JobContext {
  jobId: string | null;
  language: string | null;
}

@Injectable({ providedIn: 'root' })
export class JobContextStore {
  private readonly _jobId = signal<string | null>(null);
  private readonly _language = signal<string | null>(null);

  readonly jobId = this._jobId.asReadonly();
  readonly language = this._language.asReadonly();

  /** Convenience: true when both jobId and language are set. */
  readonly isReady = computed(() => !!this._jobId() && !!this._language());

  /** Set from a route resolver / URL listener. */
  setFromRoute(jobId: string | null, language: string | null): void {
    this._jobId.set(jobId);
    this._language.set(language);
  }

  clear(): void { this._jobId.set(null); this._language.set(null); }
}
