/**
 * SEC.3 — Front-end auth state.  Decoded JWT claims (set by `auth.interceptor`
 * once the user signs in via the gateway's OIDC redirect) flow through this
 * signal-based service.  UI uses `<has-role>` / `*hasRole` to hide actions a
 * role can't trigger.
 */
import { Injectable, computed, signal } from '@angular/core';

export type BharatRole = 'Viewer' | 'Reviewer' | 'Editor' | 'Operator' | 'Admin';

export interface BharatPrincipal {
  user: string;
  roles: BharatRole[];
}

const HIERARCHY: Record<BharatRole, BharatRole[]> = {
  Viewer:   ['Viewer'],
  Reviewer: ['Viewer', 'Reviewer'],
  Editor:   ['Viewer', 'Reviewer', 'Editor'],
  Operator: ['Viewer', 'Reviewer', 'Editor', 'Operator'],
  Admin:    ['Viewer', 'Reviewer', 'Editor', 'Operator', 'Admin'],
};

@Injectable({ providedIn: 'root' })
export class AuthService {
  /** `null` while anonymous, populated after login. */
  readonly principal = signal<BharatPrincipal | null>(null);

  readonly isAuthenticated = computed(() => this.principal() !== null);
  readonly displayName     = computed(() => this.principal()?.user ?? 'Anonymous');

  /** Returns true when the principal holds a role at-or-above `required`. */
  hasRole(required: BharatRole): boolean {
    const p = this.principal();
    if (!p) return false;
    return p.roles.some(r => HIERARCHY[r]?.includes(required));
  }

  /** Used by the auth-redirect callback to seed the principal. */
  set(principal: BharatPrincipal | null): void {
    this.principal.set(principal);
  }
}
