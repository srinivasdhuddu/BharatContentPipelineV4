import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./features/shell/shell.component').then(m => m.ShellComponent),
    children: [
      {
        path: '',
        loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent),
        title: 'Dashboard — Bharat Content Pipeline',
      },
      {
        path: 'jobs',
        loadComponent: () => import('./features/jobs/job-list/job-list.component').then(m => m.JobListComponent),
        title: 'All Jobs — Bharat Content Pipeline',
      },
      {
        path: 'jobs/new',
        loadComponent: () => import('./features/jobs/job-new/job-new.component').then(m => m.JobNewComponent),
        title: 'New Job — Bharat Content Pipeline',
      },
      {
        path: 'jobs/:id',
        loadComponent: () => import('./features/jobs/job-detail/job-detail.component').then(m => m.JobDetailComponent),
        title: 'Job Detail — Bharat Content Pipeline',
      },
      {
        // BNOS Commit 9a — Cinematic IDE shell route.
        // Composes the 7 previously-unrouted bcp-* components and reserves
        // 3 slots for Commits 13 / 14 / 15 (IntentBadge, AudienceLens, ThreadLens).
        path: 'cinematic/:jobId',
        loadComponent: () => import('./features/cinematic-ide/cinematic-ide-shell.component').then(m => m.CinematicIdeShellComponent),
        title: 'Cinematic IDE — Bharat Content Pipeline',
      },
      {
        path: 'review',
        loadComponent: () => import('./features/review/review.component').then(m => m.ReviewComponent),
        title: 'Review Queue — Bharat Content Pipeline',
      },
      {
        path: 'analytics',
        loadComponent: () => import('./features/analytics/analytics.component').then(m => m.AnalyticsComponent),
        title: 'Analytics — Bharat Content Pipeline',
      },
      {
        path: 'music-library',
        loadComponent: () => import('./features/music-library/music-library.component').then(m => m.MusicLibraryComponent),
        title: 'Music Library — Bharat Content Pipeline',
      },
      {
        path: 'characters',
        loadComponent: () => import('./features/characters/characters.component').then(m => m.CharactersComponent),
        title: 'Characters — Bharat Content Pipeline',
      },
      {
        path: 'lab/assets',
        loadComponent: () => import('./features/lab/asset-library/asset-library.component').then(m => m.AssetLibraryComponent),
        title: 'Asset Library Lab — Bharat Content Pipeline',
      },
      {
        path: 'lab/editor',
        loadComponent: () => import('./features/lab/video-edit-hub/video-edit-hub.component').then(m => m.VideoEditHubComponent),
        title: 'Video Edit Lab — Bharat Content Pipeline',
      },
      {
        path: 'lab/editor/:jobId/:language',
        loadComponent: () => import('./features/lab/scene-editor/scene-editor.component').then(m => m.SceneEditorComponent),
        title: 'Scene Editor — Bharat Content Pipeline',
      },
      // ── BNOS Phase J-1 — persona-aware surfaces ────────────────────────
      {
        // BNOS Phase J-3 — Studio (Creator persona) BENCHMARK landing.
        path: 'studio',
        loadComponent: () => import('./features/personas/studio/studio.component').then(m => m.StudioComponent),
        title: 'Studio — Bharat Content Pipeline',
      },
      {
        path: 'mission',
        loadComponent: () => import('./features/personas/mission/mission.component').then(m => m.MissionComponent),
        title: 'Mission Control — Bharat Content Pipeline',
      },
      {
        path: 'atlas',
        loadComponent: () => import('./features/personas/atlas/atlas.component').then(m => m.AtlasComponent),
        title: 'Atlas — Bharat Content Pipeline',
      },
      {
        path: 'governance',
        loadComponent: () => import('./features/personas/governance/governance.component').then(m => m.GovernanceComponent),
        title: 'Governance — Bharat Content Pipeline',
      },
      {
        path: 'conductor',
        loadComponent: () => import('./features/personas/conductor/conductor.component').then(m => m.ConductorComponent),
        title: 'Conductor — Bharat Content Pipeline',
      },
      {
        path: 'inbox',
        loadComponent: () => import('./features/personas/inbox/inbox.component').then(m => m.InboxComponent),
        title: 'Inbox — Bharat Content Pipeline',
      },
      {
        path: 'operator/:operatorId/preferences',
        loadComponent: () => import('./features/personas/operator-preferences/operator-preferences.component').then(m => m.OperatorPreferencesComponent),
        title: 'Operator Preferences — Bharat Content Pipeline',
      },
      {
        // INNOVATION-LOCK Phase 1.9 — deterministic recipe inspector.
        path: 'recipe-inspector',
        loadComponent: () => import('./features/recipe-inspector/recipe-inspector.component').then(m => m.RecipeInspectorComponent),
        title: 'Recipe Inspector — Bharat Content Pipeline',
      },
      {
        // INNOVATION-LOCK Phase 3 — (ε,δ) privacy ledger console.
        path: 'privacy-console',
        loadComponent: () => import('./features/privacy-console/privacy-console.component').then(m => m.PrivacyConsoleComponent),
        title: 'Privacy Console — Bharat Content Pipeline',
      },
      {
        // INNOVATION-LOCK Phase 4 — 2.5D parallax inspector.
        path: 'parallax-inspector',
        loadComponent: () => import('./features/parallax-inspector/parallax-inspector.component').then(m => m.ParallaxInspectorComponent),
        title: 'Parallax Inspector — Bharat Content Pipeline',
      },
      {
        // INNOVATION-LOCK Phase 5 — 3D / 3D+2.5D cinematic inspector.
        path: 'cinematic-inspector',
        loadComponent: () => import('./features/cinematic-inspector/cinematic-inspector.component').then(m => m.CinematicInspectorComponent),
        title: 'Cinematic Inspector — Bharat Content Pipeline',
      },
      {
        // INNOVATION-LOCK Phase 6 — Audit Trail (publish + provenance + external-user flow).
        path: 'audit-trail',
        loadComponent: () => import('./features/audit-trail/audit-trail.component').then(m => m.AuditTrailComponent),
        title: 'Audit Trail — Bharat Content Pipeline',
      },
      {
        // Cinema OS Phase X · A.9 KAN-11 — role-aware workspace (Creator/Director/Mythologist/EdTech/Cartoon).
        path: 'cinema-os',
        loadComponent: () => import('./features/cinema-os/cinema-os-shell.component').then(m => m.CinemaOsShellComponent),
        title: 'Cinema OS — Bharat Content Pipeline',
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
