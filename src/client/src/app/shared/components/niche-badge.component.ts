import { Component, input } from '@angular/core';
import { Niche, NICHE_META } from '../../core/models/pipeline.models';

@Component({
  selector: 'app-niche-badge',
  standalone: true,
  template: `
    <span class="inline-flex items-center gap-1 px-2 py-0.5 rounded text-xs font-medium bg-slate-700 text-slate-300">
      <span>{{ icon() }}</span>
      {{ label() }}
    </span>
  `,
})
export class NicheBadgeComponent {
  niche = input.required<Niche>();
  label() { return NICHE_META[this.niche()]?.label ?? 'Unknown'; }
  icon()  { return NICHE_META[this.niche()]?.icon  ?? '📄'; }
}
