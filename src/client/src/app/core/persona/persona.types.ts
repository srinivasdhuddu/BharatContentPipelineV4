// BNOS Phase J-1 — Persona identity types.
//
// Five canonical operator roles for the Cinematic IDE. The persona is the
// IDE's primary cognitive lens — it determines auto-routing on landing, which
// chrome cards surface first, and which subset of the 25+ cognitive primitives
// the operator sees by default.
//
// The persona is INFERRED locally from recent operator behaviour (last-7-day
// click distribution buckets) but MAY be overridden by the operator at any
// time via the persona pill in the shell chrome. The override is recorded in
// localStorage and survives across sessions; the inference re-runs daily as a
// soft suggestion only.
//
// §I-3 honoured — the persona service NEVER writes anything below the
// conductor; it is a pure local-state classifier with optional server-side
// echo for analytics (parked for Phase J-5).

export type PersonaId =
  | 'creator'
  | 'operator'
  | 'analyst'
  | 'auditor'
  | 'unassigned';

export interface PersonaDescriptor {
  readonly id: PersonaId;
  readonly label: string;
  readonly tagline: string;
  readonly defaultRoute: string;
  readonly accentClasses: string; // tailwind gradient
  readonly icon: string; // svg path (heroicons-style)
  readonly questionOfTheDay: string; // shows on landing
}

export const PERSONAS: readonly PersonaDescriptor[] = [
  {
    id: 'creator',
    label: 'Creator',
    tagline: 'The storyteller — authoring next videos',
    defaultRoute: '/jobs/new',
    accentClasses: 'from-amber-400 via-fuchsia-500 to-rose-500',
    icon: 'M12 4v16m8-8H4',
    questionOfTheDay: 'Is my next video going to be good and on-budget?',
  },
  {
    id: 'operator',
    label: 'Operator',
    tagline: 'The dispatcher — scheduling today\'s renders',
    defaultRoute: '/mission',
    accentClasses: 'from-cyan-400 via-sky-500 to-indigo-500',
    icon: 'M9 12l2 2 4-4M21 12a9 9 0 11-18 0 9 9 0 0118 0z',
    questionOfTheDay: 'What does the brain want me to render today, in what order?',
  },
  {
    id: 'analyst',
    label: 'Analyst',
    tagline: 'The strategist — population-wide cost lens',
    defaultRoute: '/atlas',
    accentClasses: 'from-emerald-400 via-teal-500 to-cyan-500',
    icon: 'M9 19v-6a2 2 0 00-2-2H5a2 2 0 00-2 2v6a2 2 0 002 2h2a2 2 0 002-2zm0 0V9a2 2 0 012-2h2a2 2 0 012 2v10m-6 0a2 2 0 002 2h2a2 2 0 002-2m0 0V5a2 2 0 012-2h2a2 2 0 012 2v14a2 2 0 01-2 2h-2a2 2 0 01-2-2z',
    questionOfTheDay: 'Where is wall-clock and cost actually going across the population?',
  },
  {
    id: 'auditor',
    label: 'Auditor',
    tagline: 'The governance reviewer — ADRs, soak, audits',
    defaultRoute: '/governance',
    accentClasses: 'from-violet-400 via-purple-500 to-fuchsia-500',
    icon: 'M9 12l2 2 4-4m5.618-4.016A11.955 11.955 0 0112 2.944a11.955 11.955 0 01-8.618 3.04A12.02 12.02 0 003 9c0 5.591 3.824 10.29 9 11.622 5.176-1.332 9-6.03 9-11.622 0-1.042-.133-2.052-.382-3.016z',
    questionOfTheDay: 'Are decisions traceable, are ADRs honoured, did multiverse soak pass?',
  },
  {
    id: 'unassigned',
    label: 'Unassigned',
    tagline: 'Pick a persona to land on your highest-leverage surface',
    defaultRoute: '/',
    accentClasses: 'from-slate-400 to-slate-600',
    icon: 'M12 6v6m0 0v6m0-6h6m-6 0H6',
    questionOfTheDay: 'What kind of work are you doing today?',
  },
];

export interface PersonaActivitySnapshot {
  readonly creator: number;
  readonly operator: number;
  readonly analyst: number;
  readonly auditor: number;
  readonly windowDays: number;
  readonly recordedAtIso: string;
}
