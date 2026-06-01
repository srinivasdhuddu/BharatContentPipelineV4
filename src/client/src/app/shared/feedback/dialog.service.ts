// UX.A.5 — Dialog service for destructive confirms (keyboard a11y baked in).
//
// Minimal native-dialog wrapper using <dialog> element APIs. Returns a Promise<boolean>
// resolving to user choice. Real richer dialog (forms etc.) lands in UX.A.5+ as needed.
import { Injectable } from '@angular/core';

export interface ConfirmOptions {
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  destructive?: boolean;
}

@Injectable({ providedIn: 'root' })
export class DialogService {
  confirm(opts: ConfirmOptions): Promise<boolean> {
    return new Promise((resolve) => {
      const dlg = document.createElement('dialog');
      dlg.setAttribute('aria-labelledby', 'dlg-title');
      dlg.setAttribute('aria-describedby', 'dlg-msg');
      dlg.className = 'rounded-lg p-6 max-w-md bg-surface text-fg-primary border border-border shadow-lg';
      const cancelLabel = opts.cancelLabel ?? 'Cancel';
      const confirmLabel = opts.confirmLabel ?? 'Confirm';
      dlg.innerHTML = `
        <h2 id="dlg-title" class="text-lg font-semibold mb-2"></h2>
        <p id="dlg-msg" class="text-sm mb-4"></p>
        <div class="flex justify-end gap-2">
          <button type="button" data-act="cancel" class="px-3 py-1 text-sm rounded bg-elevated">${cancelLabel}</button>
          <button type="button" data-act="ok" class="px-3 py-1 text-sm rounded ${opts.destructive ? 'bg-danger text-white' : 'bg-saffron-500 text-white'}">${confirmLabel}</button>
        </div>
      `;
      dlg.querySelector('#dlg-title')!.textContent = opts.title;
      dlg.querySelector('#dlg-msg')!.textContent = opts.message;
      const close = (v: boolean) => { dlg.close(); dlg.remove(); resolve(v); };
      dlg.querySelector('[data-act="cancel"]')!.addEventListener('click', () => close(false));
      dlg.querySelector('[data-act="ok"]')!.addEventListener('click', () => close(true));
      dlg.addEventListener('cancel', (e) => { e.preventDefault(); close(false); });
      document.body.appendChild(dlg);
      dlg.showModal();
      (dlg.querySelector('[data-act="ok"]') as HTMLButtonElement).focus();
    });
  }
}
