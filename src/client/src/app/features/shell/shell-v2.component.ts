// UX.A.2 — Shell v2 layout scaffold.
//
// Additive: the existing ShellComponent (used by app.routes.ts) is untouched.
// Shell v2 will become the default once UX.A.9's smoke test exercises every
// nav item under the locked tree. Until then, this is a parallel scaffold
// available at `/shell-preview` (registered in app.routes.ts at UX.A.9).
import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { NAV_TREE, NavItem } from './nav.config';

@Component({
  selector: 'bharat-shell-v2',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive, RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="grid grid-rows-[var(--bharat-shell-topbar-h)_1fr] h-screen bg-canvas text-fg-primary font-sans">
      <!-- top bar -->
      <header class="flex items-center px-4 border-b border-border bg-surface" role="banner">
        <span class="font-semibold text-saffron-500">Bharat Content Pipeline</span>
        <nav class="ml-auto flex items-center gap-3">
          <button class="text-sm text-fg-muted hover:text-fg-primary" type="button">Language</button>
          <button class="text-sm text-fg-muted hover:text-fg-primary" type="button">User</button>
        </nav>
      </header>

      <!-- 3-pane main area -->
      <div class="grid grid-cols-[var(--bharat-shell-leftrail-w)_1fr_var(--bharat-shell-rightrail-w)] overflow-hidden">
        <!-- left rail -->
        <aside class="border-r border-border bg-surface overflow-y-auto" role="navigation" aria-label="Primary">
          <ul class="py-2">
            @for (item of nav; track item.id) {
              <li>
                @if (item.route) {
                  <a [routerLink]="item.route" routerLinkActive="bg-elevated text-saffron-500"
                     [routerLinkActiveOptions]="{ exact: item.route === '/' }"
                     class="flex items-center gap-3 px-4 py-2 text-sm text-fg-muted hover:text-fg-primary hover:bg-elevated transition-colors duration-fast">
                    <span>{{ item.label }}</span>
                    @if (item.badge) { <span class="ml-auto text-xs text-saffron-400">{{ item.badge }}</span> }
                  </a>
                } @else {
                  <div class="px-4 pt-3 pb-1 text-xs uppercase tracking-wider text-fg-subtle">{{ item.label }}</div>
                  <ul>
                    @for (child of item.children; track child.id) {
                      <li>
                        <a [routerLink]="child.route" routerLinkActive="bg-elevated text-saffron-500"
                           class="flex items-center gap-3 px-8 py-2 text-sm text-fg-muted hover:text-fg-primary hover:bg-elevated transition-colors duration-fast">
                          <span>{{ child.label }}</span>
                          @if (child.badge) { <span class="ml-auto text-xs text-saffron-400">{{ child.badge }}</span> }
                        </a>
                      </li>
                    }
                  </ul>
                }
              </li>
            }
          </ul>
        </aside>

        <!-- main canvas -->
        <main class="overflow-y-auto" role="main">
          <router-outlet />
        </main>

        <!-- right rail -->
        <aside class="border-l border-border bg-surface overflow-y-auto p-4" role="complementary">
          <h2 class="text-xs uppercase tracking-wider text-fg-subtle mb-2">Notifications</h2>
          <p class="text-sm text-fg-muted">No notifications.</p>
          <h2 class="text-xs uppercase tracking-wider text-fg-subtle mt-6 mb-2">Job Queue</h2>
          <p class="text-sm text-fg-muted">Idle.</p>
        </aside>
      </div>
    </div>
  `,
  styles: [`
    @media (max-width: 1023px) {
      :host > div { grid-template-columns: 1fr !important; }
      aside { display: none; }
    }
  `],
})
export class ShellV2Component {
  protected readonly nav: NavItem[] = NAV_TREE;
  // Mobile read-only flag — features can subscribe to disable mutations < 1024 px
  readonly isReadOnly = computed(() => this.viewport() < 1024);
  private viewport = signal(typeof window !== 'undefined' ? window.innerWidth : 1280);
}
