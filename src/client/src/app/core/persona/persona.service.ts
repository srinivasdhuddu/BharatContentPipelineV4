// BNOS Phase J-1 — Persona identity & auto-routing service.
//
// Single source of truth for "who is this operator and where should they
// land?". Behaviour:
//
//   1. Operator-set override wins (localStorage `bnos.persona.override`).
//   2. Otherwise the service infers a persona from a 7-day rolling activity
//      bucket (localStorage `bnos.persona.activity` — counters per route
//      family). Buckets:
//          /jobs, /jobs/* , /studio/*           → creator
//          /mission, /conductor, /inbox         → operator
//          /atlas, /analytics                   → analyst
//          /governance                          → auditor
//   3. If neither produces a confident pick → 'unassigned'.
//
// `recordVisit(path)` is called by the persona-landing component on every
// route change (cheap, synchronous).
//
// §I-3 honoured — purely client-side; no writes below the conductor.

import { Injectable, computed, signal } from '@angular/core';
import { PERSONAS, PersonaActivitySnapshot, PersonaDescriptor, PersonaId } from './persona.types';

const OVERRIDE_KEY = 'bnos.persona.override';
const ACTIVITY_KEY = 'bnos.persona.activity';
const CONFIDENCE_THRESHOLD = 5; // need 5 visits in 7 days to claim a persona

@Injectable({ providedIn: 'root' })
export class PersonaService {
  private readonly override = signal<PersonaId | null>(this.readOverride());
  private readonly activity = signal<PersonaActivitySnapshot>(this.readActivity());

  /** Inferred or operator-overridden persona id. */
  readonly current = computed<PersonaId>(() => {
    const o = this.override();
    if (o) return o;
    return this.infer(this.activity());
  });

  /** Resolved descriptor for the current persona. */
  readonly descriptor = computed<PersonaDescriptor>(() => {
    const id = this.current();
    return PERSONAS.find(p => p.id === id) ?? PERSONAS[PERSONAS.length - 1];
  });

  /** Read-only activity snapshot for the operator-preferences surface. */
  readonly activitySnapshot = computed(() => this.activity());

  /** Operator-pinned override (or null when inference is in charge). */
  readonly overridden = computed(() => this.override());

  /** Set an explicit persona pin. Use 'unassigned' to clear and re-enter inference mode. */
  setOverride(id: PersonaId): void {
    if (id === 'unassigned') {
      this.override.set(null);
      try { localStorage.removeItem(OVERRIDE_KEY); } catch { /* ignore */ }
      return;
    }
    this.override.set(id);
    try { localStorage.setItem(OVERRIDE_KEY, id); } catch { /* ignore */ }
  }

  /**
   * Increment the persona-bucket associated with a route. Called by the
   * persona-landing component on every NavigationEnd. Decay is folded in by
   * tracking the recordedAtIso timestamp; older-than-7-day snapshots are
   * reset to a fresh zero bucket on read.
   */
  recordVisit(path: string): void {
    const bucket = this.routeToPersona(path);
    if (!bucket || bucket === 'unassigned') return;
    const cur = this.activity();
    const next: PersonaActivitySnapshot = {
      creator:  bucket === 'creator'  ? cur.creator  + 1 : cur.creator,
      operator: bucket === 'operator' ? cur.operator + 1 : cur.operator,
      analyst:  bucket === 'analyst'  ? cur.analyst  + 1 : cur.analyst,
      auditor:  bucket === 'auditor'  ? cur.auditor  + 1 : cur.auditor,
      windowDays: cur.windowDays,
      recordedAtIso: new Date().toISOString(),
    };
    this.activity.set(next);
    try { localStorage.setItem(ACTIVITY_KEY, JSON.stringify(next)); } catch { /* ignore */ }
  }

  /** Pure inference. Highest bucket above threshold wins; ties → first declared. */
  private infer(a: PersonaActivitySnapshot): PersonaId {
    const ranked: [PersonaId, number][] = [
      ['creator',  a.creator],
      ['operator', a.operator],
      ['analyst',  a.analyst],
      ['auditor',  a.auditor],
    ];
    ranked.sort((x, y) => y[1] - x[1]);
    const [topId, topCount] = ranked[0];
    return topCount >= CONFIDENCE_THRESHOLD ? topId : 'unassigned';
  }

  private routeToPersona(path: string): PersonaId | null {
    if (path.startsWith('/jobs') || path.startsWith('/studio') || path.startsWith('/cinematic')) return 'creator';
    if (path.startsWith('/mission') || path.startsWith('/conductor') || path.startsWith('/inbox')) return 'operator';
    if (path.startsWith('/atlas') || path.startsWith('/analytics')) return 'analyst';
    if (path.startsWith('/governance')) return 'auditor';
    return null;
  }

  private readOverride(): PersonaId | null {
    try {
      const raw = localStorage.getItem(OVERRIDE_KEY);
      if (!raw) return null;
      if (PERSONAS.some(p => p.id === raw)) return raw as PersonaId;
      return null;
    } catch {
      return null;
    }
  }

  private readActivity(): PersonaActivitySnapshot {
    const empty: PersonaActivitySnapshot = {
      creator: 0, operator: 0, analyst: 0, auditor: 0,
      windowDays: 7,
      recordedAtIso: new Date().toISOString(),
    };
    try {
      const raw = localStorage.getItem(ACTIVITY_KEY);
      if (!raw) return empty;
      const parsed = JSON.parse(raw) as PersonaActivitySnapshot;
      // Reset window if older than 7 days.
      const ageDays = (Date.now() - new Date(parsed.recordedAtIso).getTime()) / (1000 * 60 * 60 * 24);
      if (ageDays > parsed.windowDays) return empty;
      return parsed;
    } catch {
      return empty;
    }
  }
}
