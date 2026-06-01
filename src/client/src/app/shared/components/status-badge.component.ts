import { Component, input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { JobStatus, STATUS_META } from '../../core/models/pipeline.models';

@Component({
  selector: 'app-status-badge',
  standalone: true,
  imports: [CommonModule],
  template: `
    <span [class]="badgeClass()">
      <span class="inline-block w-1.5 h-1.5 rounded-full mr-1.5" [class]="dotClass()"></span>
      {{ label() }}
    </span>
  `,
})
export class StatusBadgeComponent {
  status = input.required<JobStatus>();

  label()     { return STATUS_META[this.status()]?.label ?? 'Unknown'; }
  color()     { return STATUS_META[this.status()]?.color ?? 'slate'; }

  badgeClass() {
    const c = this.color();
    const map: Record<string, string> = {
      slate:   'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-slate-700 text-slate-300',
      blue:    'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-blue-900/60 text-blue-300',
      cyan:    'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-cyan-900/60 text-cyan-300',
      violet:  'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-violet-900/60 text-violet-300',
      purple:  'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-purple-900/60 text-purple-300',
      indigo:  'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-indigo-900/60 text-indigo-300',
      sky:     'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-sky-900/60 text-sky-300',
      amber:   'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-amber-900/60 text-amber-300',
      emerald: 'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-emerald-900/60 text-emerald-300',
      teal:    'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-teal-900/60 text-teal-300',
      green:   'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-green-900/60 text-green-300',
      red:     'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-red-900/60 text-red-300',
      pink:    'inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-pink-900/60 text-pink-300',
    };
    return map[c] ?? map['slate'];
  }

  dotClass() {
    const c = this.color();
    const map: Record<string, string> = {
      slate:   'bg-slate-400',
      blue:    'bg-blue-400 animate-pulse',
      cyan:    'bg-cyan-400',
      violet:  'bg-violet-400 animate-pulse',
      purple:  'bg-purple-400',
      indigo:  'bg-indigo-400 animate-pulse',
      sky:     'bg-sky-400 animate-pulse',
      amber:   'bg-amber-400',
      emerald: 'bg-emerald-400',
      teal:    'bg-teal-400 animate-pulse',
      green:   'bg-green-400',
      red:     'bg-red-400',
      pink:    'bg-pink-400 animate-pulse',
    };
    return map[c] ?? 'bg-slate-400';
  }
}
