import { Component, computed, inject, OnInit, signal, OnDestroy } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { PipelineService, ServiceHealthStatus } from '../../core/services/pipeline.service';
import { PersonaService } from '../../core/persona/persona.service';
import { ConductorTickerComponent } from '../../shared/components/conductor-ticker/conductor-ticker.component';
import { DecisionExplainerComponent } from '../../shared/components/decision-explainer/decision-explainer.component';
import { Subscription, interval } from 'rxjs';
import { filter, startWith, switchMap } from 'rxjs/operators';

interface NavItem {
  label: string;
  icon: string;
  route: string;
  exact?: boolean;
  badge?: 'awaiting' | 'total';
}

const NAV_ITEMS: NavItem[] = [
  { label: 'Dashboard', icon: 'M3 12l2-2m0 0l7-7 7 7M5 10v10a1 1 0 001 1h3m10-11l2 2m-2-2v10a1 1 0 01-1 1h-3m-6 0a1 1 0 001-1v-4a1 1 0 011-1h2a1 1 0 011 1v4a1 1 0 001 1m-6 0h6', route: '/', exact: true, badge: 'awaiting' },
  { label: 'All Jobs',  icon: 'M9 5H7a2 2 0 00-2 2v12a2 2 0 002 2h10a2 2 0 002-2V7a2 2 0 00-2-2h-2M9 5a2 2 0 002 2h2a2 2 0 002-2M9 5a2 2 0 012-2h2a2 2 0 012 2', route: '/jobs', badge: 'total' },
  { label: 'New Job',   icon: 'M12 4v16m8-8H4', route: '/jobs/new' },
];

const NAV_ITEMS_REVIEW: NavItem[] = [
  { label: 'Review Queue', icon: 'M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z', route: '/review', badge: 'awaiting' },
];

const NAV_ITEMS_LIBRARY: NavItem[] = [
  { label: 'Analytics', icon: 'M9 19v-6a2 2 0 00-2-2H5a2 2 0 00-2 2v6a2 2 0 002 2h2a2 2 0 002-2zm0 0V9a2 2 0 012-2h2a2 2 0 012 2v10m-6 0a2 2 0 002 2h2a2 2 0 002-2m0 0V5a2 2 0 012-2h2a2 2 0 012 2v14a2 2 0 01-2 2h-2a2 2 0 01-2-2z', route: '/analytics' },
  { label: 'Music Library', icon: 'M9 19V6l12-3v13M9 19c0 1.105-1.343 2-3 2s-3-.895-3-2 1.343-2 3-2 3 .895 3 2zm12-3c0 1.105-1.343 2-3 2s-3-.895-3-2 1.343-2 3-2 3 .895 3 2zM9 10l12-3', route: '/music-library' },
  { label: 'Characters', icon: 'M17 20h5v-2a3 3 0 00-5.356-1.857M17 20H7m10 0v-2c0-.656-.126-1.283-.356-1.857M7 20H2v-2a3 3 0 015.356-1.857M7 20v-2c0-.656.126-1.283.356-1.857m0 0a5.002 5.002 0 019.288 0M15 7a3 3 0 11-6 0 3 3 0 016 0zm6 3a2 2 0 11-4 0 2 2 0 014 0zM7 10a2 2 0 11-4 0 2 2 0 014 0z', route: '/characters' },
];

// V3.2 — Creator Studio section
const NAV_ITEMS_STUDIO: NavItem[] = [
  { label: 'Asset Library', icon: 'M4 16l4.586-4.586a2 2 0 012.828 0L16 16m-2-2l1.586-1.586a2 2 0 012.828 0L20 14m-6-6h.01M6 20h12a2 2 0 002-2V6a2 2 0 00-2-2H6a2 2 0 00-2 2v12a2 2 0 002 2z', route: '/lab/assets' },
  { label: 'Video Edit Lab', icon: 'M15 10l4.553-2.276A1 1 0 0121 8.618v6.764a1 1 0 01-1.447.894L15 14M5 18h8a2 2 0 002-2V8a2 2 0 00-2-2H5a2 2 0 00-2 2v8a2 2 0 002 2z', route: '/lab/editor' },
];

// BNOS Phase J-1 — persona-aware brain surfaces.
const NAV_ITEMS_BRAIN: NavItem[] = [
  { label: 'Mission Control', icon: 'M9 12l2 2 4-4M21 12a9 9 0 11-18 0 9 9 0 0118 0z',                                          route: '/mission' },
  { label: 'Atlas',           icon: 'M9 19v-6a2 2 0 00-2-2H5a2 2 0 00-2 2v6a2 2 0 002 2h2a2 2 0 002-2zm0 0V9a2 2 0 012-2h2a2 2 0 012 2v10m-6 0a2 2 0 002 2h2a2 2 0 002-2m0 0V5a2 2 0 012-2h2a2 2 0 012 2v14a2 2 0 01-2 2h-2a2 2 0 01-2-2z', route: '/atlas' },
  { label: 'Inbox',           icon: 'M3 5a2 2 0 012-2h14a2 2 0 012 2v6h-4l-2 3H10l-2-3H4V5zm0 8v6a2 2 0 002 2h14a2 2 0 002-2v-6',  route: '/inbox' },
  { label: 'Conductor',       icon: 'M13 10V3L4 14h7v7l9-11h-7z',                                                                 route: '/conductor' },
  { label: 'Governance',      icon: 'M9 12l2 2 4-4m5.618-4.016A11.955 11.955 0 0112 2.944a11.955 11.955 0 01-8.618 3.04A12.02 12.02 0 003 9c0 5.591 3.824 10.29 9 11.622 5.176-1.332 9-6.03 9-11.622 0-1.042-.133-2.052-.382-3.016z', route: '/governance' },
];

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ConductorTickerComponent, DecisionExplainerComponent],
  template: `
  <div class="flex h-screen overflow-hidden bg-slate-950 relative">
    <!-- Ambient aurora background -->
    <div class="pointer-events-none fixed inset-0 -z-10">
      <div class="absolute -top-24 -left-24 w-[32rem] h-[32rem] rounded-full bg-fuchsia-600/10 blur-3xl"></div>
      <div class="absolute top-1/3 -right-24 w-[28rem] h-[28rem] rounded-full bg-amber-500/10 blur-3xl"></div>
      <div class="absolute -bottom-24 left-1/4 w-[32rem] h-[32rem] rounded-full bg-cyan-500/10 blur-3xl"></div>
    </div>

    <!-- Sidebar -->
    <aside class="hidden md:flex flex-col w-64 bg-slate-900/70 backdrop-blur-xl border-r border-white/10 shrink-0">

      <!-- Logo -->
      <div class="flex items-center gap-3 px-6 py-5 border-b border-white/5">
        <div class="w-10 h-10 rounded-xl bg-gradient-to-br from-amber-400 via-fuchsia-500 to-cyan-400 flex items-center justify-center shrink-0 shadow-lg shadow-fuchsia-500/30">
          <span class="text-white font-bold text-lg leading-none">भ</span>
        </div>
        <div>
          <div class="text-white font-semibold text-sm leading-tight">Bharat Studio</div>
          <div class="text-slate-400 text-xs">Content Pipeline v3.2</div>
        </div>
      </div>

      <!-- Nav -->
      <nav class="flex-1 px-3 py-4 space-y-1 overflow-y-auto">
        <p class="px-3 mb-2 text-xs font-semibold text-slate-500 uppercase tracking-wider">Pipeline</p>

        @for (item of navItems; track item.route) {
          <a [routerLink]="item.route"
             routerLinkActive="bg-gradient-to-r from-amber-500/20 to-fuchsia-500/10 text-amber-200 border-amber-400/40"
             [routerLinkActiveOptions]="{ exact: !!item.exact }"
             class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-slate-400 hover:text-white hover:bg-white/5 transition-all group border border-transparent">
            <svg class="w-5 h-5 shrink-0" fill="none" stroke="currentColor" stroke-width="1.5" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" [attr.d]="item.icon"/>
            </svg>
            <span class="text-sm font-medium">{{ item.label }}</span>
            @if (item.badge === 'total') {
              <span class="ml-auto bg-slate-700 text-slate-300 text-xs px-1.5 py-0.5 rounded-full">
                {{ stats().total }}
              </span>
            }
            @if (item.badge === 'awaiting' && stats().awaiting > 0) {
              <span class="ml-auto bg-amber-500 text-white text-xs px-1.5 py-0.5 rounded-full animate-pulse">
                {{ stats().awaiting }}
              </span>
            }
          </a>
        }

        <div class="pt-4">
          <p class="px-3 mb-2 text-xs font-semibold text-slate-500 uppercase tracking-wider">Review</p>
          @for (item of navItemsReview; track item.route) {
            <a [routerLink]="item.route"
               routerLinkActive="bg-gradient-to-r from-amber-500/20 to-fuchsia-500/10 text-amber-200 border-amber-400/40"
               class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-slate-400 hover:text-white hover:bg-white/5 transition-all group border border-transparent">
              <svg class="w-5 h-5 shrink-0" fill="none" stroke="currentColor" stroke-width="1.5" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" [attr.d]="item.icon"/>
              </svg>
              <span class="text-sm font-medium">{{ item.label }}</span>
              @if (item.badge === 'awaiting' && stats().awaiting > 0) {
                <span class="ml-auto bg-amber-500 text-white text-xs px-1.5 py-0.5 rounded-full animate-pulse">
                  {{ stats().awaiting }}
                </span>
              }
            </a>
          }
        </div>

        <!-- V3.2 Creator Studio -->
        <div class="pt-4">
          <div class="px-3 mb-2 flex items-center gap-2">
            <span class="text-xs font-semibold uppercase tracking-wider bg-gradient-to-r from-amber-300 to-fuchsia-400 bg-clip-text text-transparent">Creator Studio</span>
            <span class="text-[9px] px-1.5 py-0.5 rounded-full bg-gradient-to-r from-amber-500 to-fuchsia-500 text-white font-bold">NEW</span>
          </div>
          @for (item of navItemsStudio; track item.route) {
            <a [routerLink]="item.route"
               routerLinkActive="bg-gradient-to-r from-amber-500/20 to-fuchsia-500/10 text-amber-200 border-amber-400/40"
               class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-slate-400 hover:text-white hover:bg-white/5 transition-all group border border-transparent">
              <svg class="w-5 h-5 shrink-0" fill="none" stroke="currentColor" stroke-width="1.5" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" [attr.d]="item.icon"/>
              </svg>
              <span class="text-sm font-medium">{{ item.label }}</span>
            </a>
          }
        </div>

        <div class="pt-4">
          <p class="px-3 mb-2 text-xs font-semibold text-slate-500 uppercase tracking-wider">Library</p>
          @for (item of navItemsLibrary; track item.route) {
            <a [routerLink]="item.route"
               routerLinkActive="bg-gradient-to-r from-amber-500/20 to-fuchsia-500/10 text-amber-200 border-amber-400/40"
               class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-slate-400 hover:text-white hover:bg-white/5 transition-all group border border-transparent">
              <svg class="w-5 h-5 shrink-0" fill="none" stroke="currentColor" stroke-width="1.5" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" [attr.d]="item.icon"/>
              </svg>
              <span class="text-sm font-medium">{{ item.label }}</span>
            </a>
          }
        </div>

        <!-- BNOS Phase J-1 — Brain surfaces -->
        <div class="pt-4">
          <div class="px-3 mb-2 flex items-center gap-2">
            <span class="text-xs font-semibold uppercase tracking-wider bg-gradient-to-r from-cyan-300 to-fuchsia-400 bg-clip-text text-transparent">BNOS Brain</span>
            <span class="text-[9px] px-1.5 py-0.5 rounded-full bg-gradient-to-r from-cyan-500 to-fuchsia-500 text-white font-bold">J-1</span>
          </div>
          @for (item of navItemsBrain; track item.route) {
            <a [routerLink]="item.route"
               routerLinkActive="bg-gradient-to-r from-cyan-500/20 to-fuchsia-500/10 text-cyan-200 border-cyan-400/40"
               class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-slate-400 hover:text-white hover:bg-white/5 transition-all group border border-transparent">
              <svg class="w-5 h-5 shrink-0" fill="none" stroke="currentColor" stroke-width="1.5" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" [attr.d]="item.icon"/>
              </svg>
              <span class="text-sm font-medium">{{ item.label }}</span>
            </a>
          }
        </div>

        <div class="pt-4">
          <p class="px-3 mb-2 text-xs font-semibold text-slate-500 uppercase tracking-wider">Services</p>
          @for (svc of services(); track svc.name) {
            <div class="flex items-center justify-between px-3 py-1.5 text-xs text-slate-500">
              <span>{{ svc.name }}</span>
              <span [class]="svc.online ? 'text-emerald-400' : 'text-rose-400'">
                {{ svc.online ? '● Online' : '● Offline' }}
              </span>
            </div>
          }
        </div>
      </nav>

      <!-- Bottom -->
      <div class="px-4 py-4 border-t border-white/5">
        <div class="flex items-center gap-2 text-xs text-slate-500">
          <div [class]="allServicesOnline() ? 'w-2 h-2 rounded-full bg-emerald-400 animate-pulse' : 'w-2 h-2 rounded-full bg-amber-400'"></div>
          <span>{{ allServicesOnline() ? 'All services operational' : 'Some services offline' }}</span>
        </div>
      </div>
    </aside>

    <!-- Main -->
    <div class="flex-1 flex flex-col min-w-0 overflow-hidden">

      <!-- Top bar -->
      <header class="shrink-0 bg-slate-900/50 backdrop-blur-xl border-b border-white/5 px-6 py-3 flex items-center justify-between">
        <div class="flex items-center gap-3">
          <div class="md:hidden flex items-center gap-2">
            <div class="w-7 h-7 rounded bg-gradient-to-br from-amber-400 to-fuchsia-500 flex items-center justify-center">
              <span class="text-white font-bold text-sm">भ</span>
            </div>
            <span class="text-white font-semibold text-sm">Bharat Studio</span>
          </div>
        </div>

        <div class="flex items-center gap-3">
          <bnos-conductor-ticker/>
          <a [routerLink]="personaPrefRoute()"
             [title]="'Persona — ' + persona().tagline + '. Click to manage.'"
             class="hidden md:inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full border border-white/10 bg-white/5 hover:bg-white/10 transition-colors">
            <span class="w-1.5 h-1.5 rounded-full bg-gradient-to-br {{ persona().accentClasses }}"></span>
            <span class="text-[11px] uppercase tracking-wider text-slate-300">{{ persona().label }}</span>
          </a>
          <div class="text-xs text-slate-500 hidden sm:block">
            {{ stats().completed }} videos live · {{ stats().totalVideos }} total uploads
          </div>
          <a routerLink="/jobs/new"
             class="inline-flex items-center gap-1.5 px-3 py-1.5 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white text-sm font-medium rounded-lg transition-colors shadow-lg shadow-fuchsia-500/20">
            <svg class="w-4 h-4" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 4v16m8-8H4"/>
            </svg>
            New Job
          </a>
        </div>
      </header>

      <!-- Page content -->
      <main class="flex-1 overflow-y-auto p-6">
        <router-outlet/>
      </main>
    </div>

    <!-- BNOS Phase J-1 — universal Decision Explainer drawer (mounted at shell root). -->
    <bnos-decision-explainer/>
  </div>
  `,
})
export class ShellComponent implements OnInit, OnDestroy {
  private readonly svc = inject(PipelineService);
  private readonly personaSvc = inject(PersonaService);
  private readonly router = inject(Router);
  private healthSub?: Subscription;
  private routerSub?: Subscription;

  navItems = NAV_ITEMS;
  navItemsReview = NAV_ITEMS_REVIEW;
  navItemsLibrary = NAV_ITEMS_LIBRARY;
  navItemsStudio = NAV_ITEMS_STUDIO;
  navItemsBrain = NAV_ITEMS_BRAIN;

  // Persona pill (top bar). Read-only view of the persona service.
  protected readonly persona = computed(() => this.personaSvc.descriptor());
  protected readonly personaPrefRoute = computed(() => `/operator/${this.persona().id}/preferences`);

  stats = computed(() => this.svc.getStats());

  // Service health status (reactive signal).
  // This is just the initial fallback — real list comes from /api/stats/services-health.
  // Kept in sync with StatsController.GetServicesHealth so the sidebar doesn't flicker.
  services = signal<ServiceHealthStatus[]>([
    { name: 'Script Service',      online: true },
    { name: 'Translation Service', online: true },
    { name: 'Voice Service',       online: true },
    { name: 'Video Service',       online: true },
    { name: 'Style Service',       online: true },
    { name: 'Scene Intelligence',  online: true },
    { name: 'Asset Factory',       online: true },
    { name: 'Timeline Service',    online: true },
    { name: 'Cinematic Render',    online: true },
    { name: 'Media Service',       online: true },
    { name: 'Content Service',     online: true },
    { name: 'YouTube Service',     online: true }
  ]);

  // Computed: check if all services are online
  allServicesOnline = computed(() => this.services().every(s => s.online));

  ngOnInit() {
  // Ensure jobs are loaded for sidebar count
  this.svc.listJobs().subscribe();
    // Fetch service health immediately and then every 30 seconds
    this.healthSub = interval(30000).pipe(
      startWith(0),
      switchMap(() => this.svc.getServicesHealth())
    ).subscribe(response => {
      if (response.services && response.services.length > 0) {
        this.services.set(response.services);
      }
    });

    // BNOS Phase J-1 — feed the persona inference engine on every navigation.
    // The current URL is recorded immediately so a fresh load also counts.
    this.personaSvc.recordVisit(this.router.url || '/');
    this.routerSub = this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd))
      .subscribe(e => this.personaSvc.recordVisit(e.urlAfterRedirects));
  }

  ngOnDestroy() {
    this.healthSub?.unsubscribe();
    this.routerSub?.unsubscribe();
  }
}
