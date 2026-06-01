// UX.A.5 — Toast service (signals-based; non-blocking).
import { Injectable, signal } from '@angular/core';

export type ToastKind = 'success' | 'info' | 'warn' | 'error';
export interface Toast {
  id: string;
  kind: ToastKind;
  title: string;
  message?: string;
  ttlMs: number;
}

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly _toasts = signal<readonly Toast[]>([]);
  readonly toasts = this._toasts.asReadonly();

  show(kind: ToastKind, title: string, message?: string, ttlMs = 4500): string {
    const id = crypto.randomUUID();
    const t: Toast = { id, kind, title, message, ttlMs };
    this._toasts.update(list => [...list, t]);
    if (ttlMs > 0) {
      setTimeout(() => this.dismiss(id), ttlMs);
    }
    return id;
  }

  success(title: string, message?: string) { return this.show('success', title, message); }
  info(title: string, message?: string)    { return this.show('info', title, message); }
  warn(title: string, message?: string)    { return this.show('warn', title, message); }
  error(title: string, message?: string)   { return this.show('error', title, message, 8000); }

  dismiss(id: string): void {
    this._toasts.update(list => list.filter(t => t.id !== id));
  }
  clear(): void { this._toasts.set([]); }
}
