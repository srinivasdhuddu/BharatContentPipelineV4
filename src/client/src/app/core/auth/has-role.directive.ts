/**
 * SEC.3 — `*hasRole="'Editor'"` structural directive.  Hides the templated
 * element when the current principal lacks the required role.
 */
import {
  Directive,
  Input,
  TemplateRef,
  ViewContainerRef,
  effect,
  inject,
} from '@angular/core';
import { AuthService, type BharatRole } from './auth.service';

@Directive({
  selector: '[hasRole]',
  standalone: true,
})
export class HasRoleDirective {
  private readonly tpl = inject(TemplateRef<unknown>);
  private readonly vcr = inject(ViewContainerRef);
  private readonly auth = inject(AuthService);

  private required: BharatRole | null = null;

  @Input() set hasRole(value: BharatRole) {
    this.required = value;
    this.update();
  }

  constructor() {
    // Re-evaluate when the principal changes.
    effect(() => {
      // touch the signal so the effect re-runs
      this.auth.principal();
      this.update();
    });
  }

  private update(): void {
    this.vcr.clear();
    if (this.required && this.auth.hasRole(this.required)) {
      this.vcr.createEmbeddedView(this.tpl);
    }
  }
}
