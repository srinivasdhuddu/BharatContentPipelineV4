// BNOS Phase J-3 — Draft Vault.
//
// Local-only creator drafts (idea + intent + compass pose). Capped at 5
// to keep the surface focused — series creators will graduate this to a
// real channel-scoped store in Phase X3 (voice continuity profile).

import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { StudioService } from './studio.service';

@Component({
  standalone: true,
  selector: 'bnos-draft-vault-card',
  imports: [DatePipe, FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rounded-2xl border border-white/10 bg-slate-900/60 p-5 space-y-4">
      <header class="flex items-center gap-2">
        <h3 class="text-sm font-semibold text-white">Draft Vault</h3>
        <span class="ml-auto text-[11px] text-slate-400">
          {{ drafts().length }} / 5 saved · local only
        </span>
      </header>

      <div class="space-y-2">
        <input type="text"
          [ngModel]="title()" (ngModelChange)="title.set($event)"
          placeholder="Draft title"
          maxlength="120"
          class="w-full rounded-md border border-white/10 bg-white/5 px-3 py-2 text-sm text-white placeholder:text-slate-500 focus:border-amber-300/50 focus:outline-none"/>
        <textarea
          [ngModel]="idea()" (ngModelChange)="idea.set($event)"
          rows="3"
          maxlength="2000"
          placeholder="One-line idea or a few sentences. The compass pose above will be saved alongside this draft."
          class="w-full rounded-md border border-white/10 bg-white/5 px-3 py-2 text-sm text-white placeholder:text-slate-500 focus:border-amber-300/50 focus:outline-none resize-none">
        </textarea>
        <div class="flex items-center gap-2">
          <button type="button" (click)="save()"
            [disabled]="!idea().trim()"
            class="text-[11px] uppercase tracking-wider px-3 py-1.5 rounded-md font-semibold text-slate-950
                   bg-gradient-to-r from-amber-300 to-fuchsia-400 hover:brightness-110
                   disabled:from-slate-600 disabled:to-slate-700 disabled:text-slate-400 disabled:cursor-not-allowed transition">
            Save draft
          </button>
          <span class="text-[11px] text-slate-500 italic">no backend write — §I-3 honoured</span>
        </div>
      </div>

      @if (drafts().length) {
        <ul class="space-y-2 pt-2 border-t border-white/5">
          @for (d of drafts(); track d.draftId) {
            <li class="rounded-lg border border-white/5 bg-white/[0.02] p-3 space-y-1">
              <div class="flex items-baseline gap-2">
                <span class="text-sm text-white font-medium truncate">{{ d.title }}</span>
                <span class="text-[10px] uppercase tracking-wider text-slate-500">{{ d.intentId }}</span>
                <span class="ml-auto text-[10px] text-slate-500">{{ d.recordedAtIso | date:'short' }}</span>
              </div>
              <p class="text-[11px] text-slate-400 line-clamp-2">{{ d.idea }}</p>
              <div class="flex gap-2 pt-1">
                <button type="button" (click)="loadDraft(d.draftId)"
                  class="text-[10px] uppercase tracking-wider px-2 py-0.5 rounded-md border border-white/10 bg-white/5 hover:bg-white/10 text-slate-300 transition-colors">
                  Load into compass
                </button>
                <button type="button" (click)="remove(d.draftId)"
                  class="text-[10px] uppercase tracking-wider px-2 py-0.5 rounded-md border border-rose-400/20 bg-rose-500/10 hover:bg-rose-500/20 text-rose-200 transition-colors">
                  Discard
                </button>
              </div>
            </li>
          }
        </ul>
      } @else {
        <p class="text-[11px] text-slate-500 italic pt-2 border-t border-white/5">No drafts yet — save your first idea above.</p>
      }
    </article>
  `,
})
export class DraftVaultCardComponent {
  private readonly studio = inject(StudioService);

  protected readonly drafts = this.studio.drafts;
  protected readonly title = signal('');
  protected readonly idea  = signal('');

  protected save(): void {
    if (!this.idea().trim()) return;
    this.studio.saveDraft(this.title(), this.idea());
    this.title.set('');
    this.idea.set('');
  }

  protected loadDraft(id: string): void {
    this.studio.loadDraftIntoCompass(id);
  }

  protected remove(id: string): void {
    this.studio.removeDraft(id);
  }
}
